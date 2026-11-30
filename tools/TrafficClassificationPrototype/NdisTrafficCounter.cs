using System;
using System.Collections.Generic;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Klassifiziert einzelne Pakete aus Microsoft-Windows-NDIS-PacketCapture.
    /// Nur physische Adapter (uebergebene IfIndex-Liste) werden gezaehlt.
    /// Intranet = Ziel im lokalen Subnetz des lokalen Adapters, alles andere Internet.
    /// VPN-Huellen sind Internet; virtuelle Adapter werden nicht erfasst.
    /// </summary>
    internal sealed class NdisTrafficCounter
    {
        private sealed class LocalNetwork
        {
            public IPAddress Address;
            public int PrefixLength;
            public int InterfaceIndex;
            public string InterfaceName;
        }

        private readonly List<LocalNetwork> localNetworks = new List<LocalNetwork>();
        private readonly HashSet<int> physicalIndexes = new HashSet<int>();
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
        private long ipv4Packets;
        private long ipv6Packets;

        internal NdisTrafficCounter(int[] interfaceIndexes)
        {
            if (interfaceIndexes != null)
            {
                for (int i = 0; i < interfaceIndexes.Length; i++)
                {
                    this.physicalIndexes.Add(interfaceIndexes[i]);
                }
            }

            ReloadLocalNetworks();
        }

        internal IList<string> DescribeLocalNetworks()
        {
            List<string> lines = new List<string>();
            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                LocalNetwork network = this.localNetworks[i];
                lines.Add(network.Address + "/" + network.PrefixLength + "  " + network.InterfaceName + "  ifIndex " + network.InterfaceIndex);
            }

            return lines;
        }

        internal void ReloadLocalNetworks()
        {
            this.localNetworks.Clear();
            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface adapter = interfaces[i];
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                IPInterfaceProperties properties;
                try
                {
                    properties = adapter.GetIPProperties();
                }
                catch (NetworkInformationException)
                {
                    continue;
                }

                int interfaceIndex = NetworkClassifier.GetInterfaceIndex(properties);
                if (this.physicalIndexes.Count > 0 && !this.physicalIndexes.Contains(interfaceIndex))
                {
                    continue;
                }

                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != AddressFamily.InterNetwork &&
                        unicast.Address.AddressFamily != AddressFamily.InterNetworkV6)
                    {
                        continue;
                    }

                    if (unicast.Address.AddressFamily == AddressFamily.InterNetwork &&
                        unicast.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (unicast.Address.IsIPv6LinkLocal)
                    {
                        // Link-Local bleibt als Intranet-Grenze nutzbar, wird aber nicht
                        // als lokale Unicast-Adresse fuer die Zuordnung verwendet.
                        continue;
                    }

                    this.localNetworks.Add(new LocalNetwork
                    {
                        Address = unicast.Address,
                        PrefixLength = unicast.PrefixLength,
                        InterfaceIndex = interfaceIndex,
                        InterfaceName = adapter.Name
                    });
                }
            }
        }

        /// <summary>
        /// Setzt das Dedupe-Fenster zurueck. Wird im Sekundentakt aufgerufen, weil
        /// 802.11-Sequenznummern nur 12 Bit breit sind. Retries liegen im Millisekundenbereich.
        /// </summary>
        internal void ResetDedupeWindow()
        {
            this.seenSequences.Clear();
        }

        internal void HandlePacketEvent(int lowerIfIndex, ulong keywords, byte[] frame)
        {
            if (frame == null || frame.Length == 0)
            {
                return;
            }

            if (this.physicalIndexes.Count > 0 && !this.physicalIndexes.Contains(lowerIfIndex))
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
                this.oversizedFragments++;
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
            ProcessPacket(lowerIfIndex, is80211, packet);
        }

        private void ProcessPacket(int interfaceIndex, bool is80211, byte[] frame)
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
                    this.unknownPackets++;
                    return;
                }

                if (retry)
                {
                    if (!this.seenSequences.Add(sequenceKey))
                    {
                        this.duplicatePackets++;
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
                this.unknownPackets++;
                return;
            }

            this.totalPackets++;
            if (source.AddressFamily == AddressFamily.InterNetworkV6)
            {
                this.ipv6Packets++;
            }
            else
            {
                this.ipv4Packets++;
            }

            if (IPAddress.IsLoopback(source) || IPAddress.IsLoopback(destination))
            {
                this.unknownPackets++;
                return;
            }

            LocalNetwork localSource = FindLocal(source);
            LocalNetwork localDestination = FindLocal(destination);
            if (localSource == null && localDestination == null)
            {
                this.unknownPackets++;
                return;
            }

            if (localSource != null && localDestination != null)
            {
                this.localInternalPackets++;
                return;
            }

            bool isUpload = localSource != null && localDestination == null;
            IPAddress remote = isUpload ? destination : source;
            LocalNetwork local = isUpload ? localSource : localDestination;

            bool isIntranet = IsLocalScope(remote) ||
                NetworkClassifier.IsInSameSubnet(local.Address, remote, local.PrefixLength);

            if (isIntranet)
            {
                if (isUpload)
                {
                    this.intranetUploadBytes += frameLength;
                }
                else
                {
                    this.intranetDownloadBytes += frameLength;
                }

                this.intranetPackets++;
            }
            else
            {
                if (isUpload)
                {
                    this.internetUploadBytes += frameLength;
                }
                else
                {
                    this.internetDownloadBytes += frameLength;
                }

                this.internetPackets++;
            }
        }

        internal static bool IsLocalScope(IPAddress address)
        {
            if (address == null)
            {
                return false;
            }

            if (address.AddressFamily == AddressFamily.InterNetwork)
            {
                string text = address.ToString();
                if (text == "255.255.255.255")
                {
                    return true;
                }

                byte[] bytes = address.GetAddressBytes();
                // 224.0.0.0/4: Multicast ist link-lokal (mDNS/SSDP), nicht Internet.
                return (bytes[0] & 0xF0) == 0xE0;
            }

            if (address.AddressFamily == AddressFamily.InterNetworkV6)
            {
                return address.IsIPv6LinkLocal || address.IsIPv6Multicast;
            }

            return false;
        }

        private LocalNetwork FindLocal(IPAddress address)
        {
            for (int i = 0; i < this.localNetworks.Count; i++)
            {
                if (this.localNetworks[i].Address.Equals(address))
                {
                    return this.localNetworks[i];
                }
            }

            return null;
        }

        internal long IntranetDownloadBytes { get { return this.intranetDownloadBytes; } }
        internal long IntranetUploadBytes { get { return this.intranetUploadBytes; } }
        internal long InternetDownloadBytes { get { return this.internetDownloadBytes; } }
        internal long InternetUploadBytes { get { return this.internetUploadBytes; } }
        internal long IntranetPackets { get { return this.intranetPackets; } }
        internal long InternetPackets { get { return this.internetPackets; } }
        internal long DuplicatePackets { get { return this.duplicatePackets; } }
        internal long LocalInternalPackets { get { return this.localInternalPackets; } }
        internal long UnknownPackets { get { return this.unknownPackets; } }
        internal long TotalPackets { get { return this.totalPackets; } }
        internal long OversizedFragments { get { return this.oversizedFragments; } }
        internal long Ipv4Packets { get { return this.ipv4Packets; } }
        internal long Ipv6Packets { get { return this.ipv6Packets; } }
    }
}



