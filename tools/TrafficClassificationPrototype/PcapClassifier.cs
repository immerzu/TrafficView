using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using PacketDotNet;
using PacketDotNet.Ieee80211;
using PacketDotNet.Utils;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Wertet ein pcapng (aus netsh trace + etl2pcapng) mit PacketDotNet aus.
    /// Zwei Kategorien: Intranet (Ziel im eigenen Subnetz) und Internet (alles andere,
    /// inklusive verschluesselter VPN-Huelle). Nur physische Adapter (kein Tunnel,
    /// kein Loopback) werden als lokale Adressen verwendet.
    /// </summary>
    internal static class PcapClassifier
    {
        private sealed class LocalAddress
        {
            public IPAddress Address;
            public int PrefixLength;
            public string InterfaceName;
        }

        private sealed class Counter
        {
            public long DownloadBytes;
            public long UploadBytes;
            public long DownloadPackets;
            public long UploadPackets;
        }

        private static int Main(string[] args)
        {
            string pcapPath = ReadArgument(args, "--pcap");
            string jsonPath = ReadArgument(args, "--json");
            string physicalAdapters = ReadArgument(args, "--physical-adapters");
            if (string.IsNullOrWhiteSpace(pcapPath) || !File.Exists(pcapPath))
            {
                Console.Error.WriteLine("pcapng-Datei fehlt: " + pcapPath);
                return 2;
            }

            List<LocalAddress> localAddresses = LoadLocalAddresses(physicalAdapters);
            if (localAddresses.Count == 0)
            {
                Console.Error.WriteLine("Keine physische lokale Adresse gefunden.");
                return 3;
            }

            Console.WriteLine("Lokale physische Adressen:");
            foreach (LocalAddress local in localAddresses)
            {
                Console.WriteLine("  " + local.Address + "/" + local.PrefixLength + "  " + local.InterfaceName);
            }

            Counter intranet = new Counter();
            Counter internet = new Counter();
            long loopbackPackets = 0L;
            long unknownPackets = 0L;
            long totalPackets = 0L;
            long localInternalPackets = 0L;
            long skipShort = 0L;
            long duplicatePackets = 0L;
            HashSet<ulong> seenSequences = new HashSet<ulong>();
            long skipNotData = 0L;
            long skipProtected = 0L;
            long skipRetry = 0L;
            long skipNoLlc = 0L;
            long skipNotIp = 0L;
            long localInternalBytes = 0L;

            List<PcapNgReader.Block> blocks = PcapNgReader.Read(pcapPath);

            if (HasArgument(args, "--dump"))
            {
                Console.WriteLine("Bloecke: " + blocks.Count.ToString(CultureInfo.InvariantCulture));
                for (int d = 0; d < blocks.Count && d < 5; d++)
                {
                    PcapNgReader.Block sample = blocks[d];
                    StringBuilder hex = new StringBuilder();
                    for (int h = 0; h < sample.Data.Length && h < 24; h++)
                    {
                        hex.Append(sample.Data[h].ToString("X2", CultureInfo.InvariantCulture) + " ");
                    }
                    Console.WriteLine("  LinkType=" + sample.LinkType + " captured=" + sample.Data.Length +
                        " original=" + sample.OriginalLength + " bytes=" + hex.ToString().Trim());
                    try
                    {
                        Packet parsed = sample.LinkType == 105
                            ? (Packet)MacFrame.ParsePacket(new ByteArraySegment(sample.Data))
                            : Packet.ParsePacket((LinkLayers)sample.LinkType, sample.Data);
                        Console.WriteLine("    parsed=" + parsed.GetType().FullName +
                            " payload=" + (parsed.PayloadPacket == null ? "null" : parsed.PayloadPacket.GetType().FullName));
                        IPv4Packet parsedV4 = parsed.Extract<IPv4Packet>();
                        IPv6Packet parsedV6 = parsed.Extract<IPv6Packet>();
                        Console.WriteLine("    ipv4=" + (parsedV4 == null ? "null" : parsedV4.SourceAddress + "->" + parsedV4.DestinationAddress) +
                            " ipv6=" + (parsedV6 == null ? "null" : parsedV6.SourceAddress + "->" + parsedV6.DestinationAddress));
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine("    EX " + ex.GetType().Name + ": " + ex.Message);
                    }
                }

                return 0;
            }

            for (int i = 0; i < blocks.Count; i++)
            {
                PcapNgReader.Block block = blocks[i];
                totalPackets++;

                Packet packet;
                try
                {
                    if (block.LinkType == 105)
                    {
                        // netsh trace liefert auf WLAN rohe 802.11-Frames (LINKTYPE_IEEE802_11).
                        // PacketDotNet dekodiert deren Nutzlast nicht, daher wird der
                        // LLC/SNAP-Kopf entfernt und als Ethernet-Frame weitergegeben.
                        // Retry-Frames werden anhand von Sender-MAC und Sequenznummer
                        // dedupliziert (nur bekannte Duplikate werden verworfen).
                        if (block.Data.Length >= 24 && ((block.Data[0] >> 2) & 0x3) == 2)
                        {
                            ulong sequenceKey = 0UL;
                            for (int macByte = 10; macByte <= 15; macByte++)
                            {
                                sequenceKey = (sequenceKey << 8) | (ulong)block.Data[macByte];
                            }

                            uint sequenceControl = (uint)((block.Data[22] | (block.Data[23] << 8)) & 0xFFFF);
                            sequenceKey = (sequenceKey << 16) | sequenceControl;
                            bool isNewSequence = seenSequences.Add(sequenceKey);
                            if (!isNewSequence && (block.Data[1] & 0x08) != 0)
                            {
                                duplicatePackets++;
                                continue;
                            }
                        }

                        SkipReason reason;
                        byte[] ethernetFrame = Convert80211ToEthernet(block.Data, out reason);
                        if (ethernetFrame == null)
                        {
                            unknownPackets++;
                            switch (reason)
                            {
                                case SkipReason.Short: skipShort++; break;
                                case SkipReason.NotData: skipNotData++; break;
                                case SkipReason.Protected: skipProtected++; break;
                                case SkipReason.Retry: skipRetry++; break;
                                case SkipReason.NoLlc: skipNoLlc++; break;
                                case SkipReason.NotIp: skipNotIp++; break;
                            }

                            continue;
                        }

                        packet = Packet.ParsePacket(LinkLayers.Ethernet, ethernetFrame);
                    }
                    else
                    {
                        packet = Packet.ParsePacket((LinkLayers)block.LinkType, block.Data);
                    }
                }
                catch (Exception)
                {
                    unknownPackets++;
                    continue;
                }

                IPv4Packet ipv4 = packet.Extract<IPv4Packet>();
                IPv6Packet ipv6 = packet.Extract<IPv6Packet>();
                if (ipv4 == null && ipv6 == null)
                {
                    unknownPackets++;
                    continue;
                }

                IPAddress source = ipv4 != null ? ipv4.SourceAddress : ipv6.SourceAddress;
                IPAddress destination = ipv4 != null ? ipv4.DestinationAddress : ipv6.DestinationAddress;

                if (IPAddress.IsLoopback(source) || IPAddress.IsLoopback(destination))
                {
                    loopbackPackets++;
                    continue;
                }

                LocalAddress localSource = FindLocal(localAddresses, source);
                LocalAddress localDestination = FindLocal(localAddresses, destination);
                if (localSource == null && localDestination == null)
                {
                    unknownPackets++;
                    continue;
                }

                if (localSource != null && localDestination != null)
                {
                    // Verkehr zwischen zwei lokalen physischen Adaptern: keine der beiden
                    // Kategorien, wird separat gefuehrt (keine Vermischung).
                    localInternalPackets++;
                    localInternalBytes += block.OriginalLength;
                    continue;
                }

                bool isUpload = localSource != null && localDestination == null;
                IPAddress remote = isUpload ? destination : source;
                LocalAddress local = isUpload ? localSource : localDestination;

                bool isIntranet = IsInSubnet(local.Address, remote, local.PrefixLength);
                Counter counter = isIntranet ? intranet : internet;
                if (isUpload)
                {
                    counter.UploadBytes += block.OriginalLength;
                    counter.UploadPackets++;
                }
                else
                {
                    counter.DownloadBytes += block.OriginalLength;
                    counter.DownloadPackets++;
                }
            }

            Console.WriteLine();
            Console.WriteLine("Verkehrsart   Download          Upload            Pakete");
            Console.WriteLine("---------------------------------------------------------------");
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Intranet      {0,-16} {1,-16} {2}",
                FormatBytes(intranet.DownloadBytes), FormatBytes(intranet.UploadBytes),
                (intranet.DownloadPackets + intranet.UploadPackets).ToString(CultureInfo.InvariantCulture)));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Internet      {0,-16} {1,-16} {2}",
                FormatBytes(internet.DownloadBytes), FormatBytes(internet.UploadBytes),
                (internet.DownloadPackets + internet.UploadPackets).ToString(CultureInfo.InvariantCulture)));
            Console.WriteLine("---------------------------------------------------------------");
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Gesamt        {0,-16} {1,-16} {2}",
                FormatBytes(intranet.DownloadBytes + internet.DownloadBytes),
                FormatBytes(intranet.UploadBytes + internet.UploadBytes),
                (intranet.DownloadPackets + internet.DownloadPackets + intranet.UploadPackets + internet.UploadPackets).ToString(CultureInfo.InvariantCulture)));
            Console.WriteLine();
            Console.WriteLine("Pakete gesamt: " + totalPackets.ToString(CultureInfo.InvariantCulture) +
                ", Loopback: " + loopbackPackets.ToString(CultureInfo.InvariantCulture) +
                ", zwischen lokalen Adaptern: " + localInternalPackets.ToString(CultureInfo.InvariantCulture) +
                ", Duplikate (Retry) " + duplicatePackets.ToString(CultureInfo.InvariantCulture) +
                ", 802.11 nicht nutzbar: Management/Kontrolle " + skipNotData.ToString(CultureInfo.InvariantCulture) +
                ", geschuetzt " + skipProtected.ToString(CultureInfo.InvariantCulture) +
                ", Retry " + skipRetry.ToString(CultureInfo.InvariantCulture) +
                ", kein LLC " + skipNoLlc.ToString(CultureInfo.InvariantCulture) +
                ", kein IP " + skipNotIp.ToString(CultureInfo.InvariantCulture) +
                ", kurz " + skipShort.ToString(CultureInfo.InvariantCulture) +
                ", nicht klassifizierbar: " + unknownPackets.ToString(CultureInfo.InvariantCulture));

            if (!string.IsNullOrWhiteSpace(jsonPath))
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("{");
                builder.AppendLine("  \"intranetDownloadBytes\": " + intranet.DownloadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"intranetUploadBytes\": " + intranet.UploadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"internetDownloadBytes\": " + internet.DownloadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"internetUploadBytes\": " + internet.UploadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"intranetPackets\": " + (intranet.DownloadPackets + intranet.UploadPackets).ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"internetPackets\": " + (internet.DownloadPackets + internet.UploadPackets).ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"totalPackets\": " + totalPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"loopbackPackets\": " + loopbackPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"localInternalPackets\": " + localInternalPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"localInternalBytes\": " + localInternalBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"unknownPackets\": " + unknownPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"skipNotData\": " + skipNotData.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"skipProtected\": " + skipProtected.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"skipRetry\": " + skipRetry.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"skipNoLlc\": " + skipNoLlc.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"skipNotIp\": " + skipNotIp.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"skipShort\": " + skipShort.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"duplicatePackets\": " + duplicatePackets.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("}");
                File.WriteAllText(jsonPath, builder.ToString(), new UTF8Encoding(false));
            }

            return 0;
        }

        /// <summary>
        /// Wandelt einen rohen 802.11-Datenframe in einen Ethernet-Frame um.
        /// Liefert null fuer Management-/Kontrollframes, verschluesselte Frames,
        /// Retransmissionen (Retry-Bit) und Frames ohne LLC/SNAP-IP-Nutzlast.
        /// </summary>
        private enum SkipReason
        {
            None,
            Short,
            NotData,
            Protected,
            Retry,
            NoLlc,
            NotIp
        }

        private static byte[] Convert80211ToEthernet(byte[] data, out SkipReason reason)
        {
            reason = SkipReason.None;
            if (data == null || data.Length < 24)
            {
                reason = SkipReason.Short;
                return null;
            }

            int frameControl = data[0] | (data[1] << 8);
            int frameType = (frameControl >> 2) & 0x3;
            int subType = (frameControl >> 4) & 0xF;
            if (frameType != 2)
            {
                reason = SkipReason.NotData;
                return null;
            }

            int flags = data[1];
            bool toDs = (flags & 0x01) != 0;
            bool fromDs = (flags & 0x02) != 0;
            bool protectedFrame = (flags & 0x40) != 0;
            if (protectedFrame)
            {
                reason = SkipReason.Protected;
                return null;
            }

            int headerLength = 24;
            if (toDs && fromDs)
            {
                headerLength += 6;
            }

            bool qos = (subType & 0x8) != 0;
            if (qos)
            {
                headerLength += 2;
                if ((flags & 0x80) != 0)
                {
                    headerLength += 4;
                }
            }

            if (data.Length < headerLength + 8)
            {
                reason = SkipReason.Short;
                return null;
            }

            int llc = headerLength;
            if (data[llc] != 0xAA || data[llc + 1] != 0xAA || data[llc + 2] != 0x03)
            {
                reason = SkipReason.NoLlc;
                return null;
            }

            int etherType = (data[llc + 6] << 8) | data[llc + 7];
            if (etherType != 0x0800 && etherType != 0x86DD && etherType != 0x0806)
            {
                reason = SkipReason.NotIp;
                return null;
            }

            int payloadLength = data.Length - (llc + 8);
            byte[] ethernet = new byte[14 + payloadLength];
            ethernet[12] = (byte)(etherType >> 8);
            ethernet[13] = (byte)(etherType & 0xFF);
            Array.Copy(data, llc + 8, ethernet, 14, payloadLength);
            return ethernet;
        }

        private static List<LocalAddress> LoadLocalAddresses(string physicalAdapters)
        {
            List<LocalAddress> addresses = new List<LocalAddress>();
            HashSet<string> allowedNames = null;
            if (!string.IsNullOrWhiteSpace(physicalAdapters))
            {
                allowedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in physicalAdapters.Split(new char[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    allowedNames.Add(name.Trim());
                }
            }

            NetworkInterface[] interfaces = NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < interfaces.Length; i++)
            {
                NetworkInterface adapter = interfaces[i];
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
                {
                    continue;
                }

                if (allowedNames != null && !allowedNames.Contains(adapter.Name))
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

                foreach (UnicastIPAddressInformation unicast in properties.UnicastAddresses)
                {
                    if (unicast.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork &&
                        unicast.Address.AddressFamily != System.Net.Sockets.AddressFamily.InterNetworkV6)
                    {
                        continue;
                    }

                    if (unicast.Address.IsIPv6LinkLocal || unicast.Address.ToString().StartsWith("169.254.", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    addresses.Add(new LocalAddress
                    {
                        Address = unicast.Address,
                        PrefixLength = unicast.PrefixLength,
                        InterfaceName = adapter.Name
                    });
                }
            }

            return addresses;
        }

        private static LocalAddress FindLocal(List<LocalAddress> localAddresses, IPAddress address)
        {
            for (int i = 0; i < localAddresses.Count; i++)
            {
                if (localAddresses[i].Address.Equals(address))
                {
                    return localAddresses[i];
                }
            }

            return null;
        }

        private static bool IsInSubnet(IPAddress local, IPAddress remote, int prefixLength)
        {
            if (local == null || remote == null || local.AddressFamily != remote.AddressFamily)
            {
                return false;
            }

            byte[] left = local.GetAddressBytes();
            byte[] right = remote.GetAddressBytes();
            int fullBytes = prefixLength / 8;
            int remainingBits = prefixLength % 8;
            for (int i = 0; i < fullBytes && i < left.Length; i++)
            {
                if (left[i] != right[i])
                {
                    return false;
                }
            }

            if (remainingBits == 0)
            {
                return true;
            }

            int mask = (0xFF << (8 - remainingBits)) & 0xFF;
            return (left[fullBytes] & mask) == (right[fullBytes] & mask);
        }

        private static string FormatBytes(long bytes)
        {
            string[] units = new string[] { "B", "KB", "MB", "GB" };
            double value = Math.Max(0L, bytes);
            int unit = 0;
            while (value >= 1024D && unit < units.Length - 1)
            {
                value /= 1024D;
                unit++;
            }

            return string.Format(CultureInfo.InvariantCulture, "{0:0.0} {1}", value, units[unit]);
        }

        private static bool HasArgument(string[] args, string name)
        {
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static string ReadArgument(string[] args, string name)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}








