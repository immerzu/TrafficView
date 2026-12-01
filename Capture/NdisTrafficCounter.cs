using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace TrafficView.Capture
{
    /// <summary>
    /// Zaehlt vier Werte: Intranet/Internet jeweils Download und Upload.
    /// Nur physische Adapter; VPN-Huellen zaehlen als Internet.
    /// </summary>
    internal sealed class NdisTrafficCounter
    {
        private readonly NetworkState networkState;
        private readonly IPAddress verificationPeer;
        private readonly Dictionary<string, byte[]> seenSequences = new Dictionary<string, byte[]>();
        private readonly object dedupeSync = new object();
        private readonly object usageSync = new object();
        private readonly Dictionary<DateTime, long[]> internetDays = new Dictionary<DateTime, long[]>();
        private readonly Dictionary<string, List<byte>> fragmentBuffers = new Dictionary<string, List<byte>>();
        private readonly Dictionary<string, DateTime> fragmentDates = new Dictionary<string, DateTime>();

        private long intranetDownloadBytes;
        private long intranetUploadBytes;
        private long internetDownloadBytes;
        private long internetUploadBytes;
        private long intranetPackets;
        private long internetPackets;
        private long duplicatePackets;
        private long duplicateBytes;
        private long distinctRetryPackets;
        private long localInternalPackets;
        private long unknownPackets;
        private long totalPackets;
        private long oversizedFragments;
        private long incompletePackets;
        private long peerLocalDownload, peerLocalUpload, peerInternetDownload, peerInternetUpload;

        internal NdisTrafficCounter(NetworkState networkState) : this(networkState, null)
        {
        }

        internal NdisTrafficCounter(NetworkState networkState, IPAddress verificationPeer)
        {
            this.networkState = networkState;
            this.verificationPeer = verificationPeer;
        }

        internal void ResetDedupeWindow()
        {
            lock (this.dedupeSync) { this.seenSequences.Clear(); }
        }

        internal void HandlePacketEvent(int lowerIfIndex, ulong keywords, byte[] frame)
        {
            HandlePacketEvent(lowerIfIndex, keywords, frame, DateTime.Now);
        }

        internal void HandlePacketEvent(int lowerIfIndex, ulong keywords, byte[] frame, DateTime capturedLocal)
        {
            HandlePacketEvent(lowerIfIndex, keywords, frame, capturedLocal, 0);
        }

        internal void HandlePacketEvent(int lowerIfIndex, ulong keywords, byte[] frame, DateTime capturedLocal, int processorNumber)
        {
            if (frame == null || frame.Length == 0 || !this.networkState.IsPhysical(lowerIfIndex))
            {
                return;
            }

            bool is80211 = (keywords & 0x10000UL) != 0UL;
            bool isSend = (keywords & 0x100000000UL) != 0UL;
            bool isStart = (keywords & 0x40000000UL) != 0UL;
            bool isEnd = (keywords & 0x80000000UL) != 0UL;

            string bufferKey = lowerIfIndex + "/" + processorNumber + "/" + (is80211 ? "w" : "e") + "/" + (isSend ? "s" : "r");
            List<byte> buffer;
            if (!this.fragmentBuffers.TryGetValue(bufferKey, out buffer))
            {
                buffer = new List<byte>(2048);
                this.fragmentBuffers[bufferKey] = buffer;
            }

            if (isStart && buffer.Count > 0)
            {
                Interlocked.Increment(ref this.incompletePackets);
                buffer.Clear();
            }

            if ((keywords & 0x2000000UL) != 0UL || (!isStart && buffer.Count == 0))
            {
                Interlocked.Increment(ref this.incompletePackets);
                buffer.Clear();
                return;
            }
            if (isStart) { this.fragmentDates[bufferKey] = capturedLocal; }

            if (buffer.Count + frame.Length > 1048576)
            {
                Interlocked.Increment(ref this.oversizedFragments);
                buffer.Clear();
                return;
            }

            buffer.AddRange(frame);

            if (!isEnd)
            {
                return;
            }

            byte[] packet = buffer.ToArray();
            buffer.Clear();
            ProcessPacket(lowerIfIndex, is80211, packet, this.fragmentDates[bufferKey]);
        }

        private void ProcessPacket(int interfaceIndex, bool is80211, byte[] frame, DateTime capturedLocal)
        {
            int frameLength = frame.Length;
            byte[] ethernet = frame;

            if (is80211)
            {
                ulong sequenceKey;
                bool retry;
                ethernet = NdisPacketParser.Convert80211(frame, out retry, out sequenceKey);
                if (ethernet == null)
                {
                    Interlocked.Increment(ref this.unknownPackets);
                    return;
                }

                // Sequence numbers are only 12 bits and are independent per QoS
                // traffic identifier. They wrap quickly during parallel transfers.
                // A matching sequence alone does NOT prove a duplicate packet.
                string identity = interfaceIndex + "/" + sequenceKey + "/" + NdisPacketParser.Get80211TrafficId(frame);
                lock (this.dedupeSync)
                {
                    byte[] previous;
                    if (retry && this.seenSequences.TryGetValue(identity, out previous))
                    {
                        if (SamePacket(previous, ethernet))
                        {
                            Interlocked.Increment(ref this.duplicatePackets);
                            Interlocked.Add(ref this.duplicateBytes, frameLength);
                            return;
                        }
                        Interlocked.Increment(ref this.distinctRetryPackets);
                    }
                    this.seenSequences[identity] = ethernet;
                }
            }

            IPAddress source;
            IPAddress destination;
            if (!NdisPacketParser.TryGetEndpoints(ethernet, out source, out destination))
            {
                Interlocked.Increment(ref this.unknownPackets);
                return;
            }

            Interlocked.Increment(ref this.totalPackets);

            if (IPAddress.IsLoopback(source) || IPAddress.IsLoopback(destination))
            {
                Interlocked.Increment(ref this.unknownPackets);
                return;
            }

            NetworkState.LocalNetwork localSource = this.networkState.FindLocal(source);
            NetworkState.LocalNetwork localDestination = this.networkState.FindLocal(destination);
            if (localSource == null && localDestination == null)
            {
                Interlocked.Increment(ref this.unknownPackets);
                return;
            }

            if (localSource != null && localDestination != null)
            {
                Interlocked.Increment(ref this.localInternalPackets);
                return;
            }

            bool isUpload = localSource != null && localDestination == null;
            IPAddress remote = isUpload ? destination : source;
            NetworkState.LocalNetwork local = isUpload ? localSource : localDestination;

            bool isIntranet = this.networkState.IsLocalDestination(remote, local);
            if (this.verificationPeer != null && this.verificationPeer.Equals(remote))
            {
                if (isIntranet)
                {
                    if (isUpload) { Interlocked.Add(ref this.peerLocalUpload, frameLength); }
                    else { Interlocked.Add(ref this.peerLocalDownload, frameLength); }
                }
                else
                {
                    if (isUpload) { Interlocked.Add(ref this.peerInternetUpload, frameLength); }
                    else { Interlocked.Add(ref this.peerInternetDownload, frameLength); }
                }
            }
            lock (this.usageSync)
            {
                long[] day;
                if (!this.internetDays.TryGetValue(capturedLocal.Date, out day))
                {
                    day = new long[2];
                    this.internetDays.Add(capturedLocal.Date, day);
                }
                if (!isIntranet) { day[isUpload ? 1 : 0] += frameLength; }
            }

            if (isIntranet)
            {
                if (isUpload)
                {
                    Interlocked.Add(ref this.intranetUploadBytes, frameLength);
                }
                else
                {
                    Interlocked.Add(ref this.intranetDownloadBytes, frameLength);
                }

                Interlocked.Increment(ref this.intranetPackets);
            }
            else
            {
                if (isUpload)
                {
                    Interlocked.Add(ref this.internetUploadBytes, frameLength);
                }
                else
                {
                    Interlocked.Add(ref this.internetDownloadBytes, frameLength);
                }

                Interlocked.Increment(ref this.internetPackets);
            }
        }

        internal long IntranetDownloadBytes { get { return Interlocked.Read(ref this.intranetDownloadBytes); } }
        internal long IntranetUploadBytes { get { return Interlocked.Read(ref this.intranetUploadBytes); } }
        internal long InternetDownloadBytes { get { return Interlocked.Read(ref this.internetDownloadBytes); } }
        internal long InternetUploadBytes { get { return Interlocked.Read(ref this.internetUploadBytes); } }
        internal long IntranetPackets { get { return Interlocked.Read(ref this.intranetPackets); } }
        internal long InternetPackets { get { return Interlocked.Read(ref this.internetPackets); } }
        internal long DuplicatePackets { get { return Interlocked.Read(ref this.duplicatePackets); } }
        internal long DuplicateBytes { get { return Interlocked.Read(ref this.duplicateBytes); } }
        internal long DistinctRetryPackets { get { return Interlocked.Read(ref this.distinctRetryPackets); } }
        internal long LocalInternalPackets { get { return Interlocked.Read(ref this.localInternalPackets); } }
        internal long UnknownPackets { get { return Interlocked.Read(ref this.unknownPackets); } }
        internal long TotalPackets { get { return Interlocked.Read(ref this.totalPackets); } }
        internal long OversizedFragments { get { return Interlocked.Read(ref this.oversizedFragments) + Interlocked.Read(ref this.incompletePackets); } }
        internal long PeerLocalDownload { get { return Interlocked.Read(ref this.peerLocalDownload); } }
        internal long PeerLocalUpload { get { return Interlocked.Read(ref this.peerLocalUpload); } }
        internal long PeerInternetDownload { get { return Interlocked.Read(ref this.peerInternetDownload); } }
        internal long PeerInternetUpload { get { return Interlocked.Read(ref this.peerInternetUpload); } }

        internal Dictionary<DateTime, long[]> GetInternetDays()
        {
            Dictionary<DateTime, long[]> result = new Dictionary<DateTime, long[]>();
            lock (this.usageSync)
            {
                foreach (KeyValuePair<DateTime, long[]> pair in this.internetDays)
                {
                    result.Add(pair.Key, (long[])pair.Value.Clone());
                }
            }
            return result;
        }

        private static bool SamePacket(byte[] left, byte[] right)
        {
            if (left.Length != right.Length) { return false; }
            for (int i = 0; i < left.Length; i++)
            {
                if (left[i] != right[i]) { return false; }
            }
            return true;
        }
    }
}
