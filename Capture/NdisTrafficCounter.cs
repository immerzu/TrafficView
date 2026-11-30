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
        private readonly HashSet<ulong> seenSequences = new HashSet<ulong>();
        private readonly Dictionary<string, List<byte>> fragmentBuffers = new Dictionary<string, List<byte>>();

        private long intranetDownloadBytes;
        private long intranetUploadBytes;
        private long internetDownloadBytes;
        private long internetUploadBytes;
        private long intranetPackets;
        private long internetPackets;
        private long duplicatePackets;
        private long localInternalPackets;
        private long unknownPackets;
        private long totalPackets;
        private long oversizedFragments;

        internal NdisTrafficCounter(NetworkState networkState)
        {
            this.networkState = networkState;
        }

        internal void ResetDedupeWindow()
        {
            this.seenSequences.Clear();
        }

        internal void HandlePacketEvent(int lowerIfIndex, ulong keywords, byte[] frame)
        {
            if (frame == null || frame.Length == 0 || !this.networkState.IsPhysical(lowerIfIndex))
            {
                return;
            }

            bool is80211 = (keywords & 0x10000UL) != 0UL;
            bool isSend = (keywords & 0x100000000UL) != 0UL;
            bool isStart = (keywords & 0x40000000UL) != 0UL;
            bool isEnd = (keywords & 0x80000000UL) != 0UL;

            string bufferKey = lowerIfIndex + "/" + (is80211 ? "w" : "e") + "/" + (isSend ? "s" : "r");
            List<byte> buffer;
            if (!this.fragmentBuffers.TryGetValue(bufferKey, out buffer))
            {
                buffer = new List<byte>(2048);
                this.fragmentBuffers[bufferKey] = buffer;
            }

            if (isStart && buffer.Count > 0)
            {
                buffer.Clear();
            }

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
            ProcessPacket(is80211, packet);
        }

        private void ProcessPacket(bool is80211, byte[] frame)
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

                if (retry)
                {
                    if (!this.seenSequences.Add(sequenceKey))
                    {
                        Interlocked.Increment(ref this.duplicatePackets);
                        return;
                    }
                }
                else
                {
                    this.seenSequences.Add(sequenceKey);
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

            bool isIntranet = NetworkState.IsLocalScope(remote) ||
                NetworkState.IsInSameSubnet(local.Address, remote, local.PrefixLength);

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
        internal long LocalInternalPackets { get { return Interlocked.Read(ref this.localInternalPackets); } }
        internal long UnknownPackets { get { return Interlocked.Read(ref this.unknownPackets); } }
        internal long TotalPackets { get { return Interlocked.Read(ref this.totalPackets); } }
        internal long OversizedFragments { get { return Interlocked.Read(ref this.oversizedFragments); } }
    }
}
