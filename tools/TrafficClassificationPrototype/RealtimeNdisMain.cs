using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace TrafficClassificationPrototype
{
    /// <summary>
    /// Kommandozeile des Echtzeit-Prototyps (TV-NET-007).
    /// </summary>
    internal static class RealtimeNdisMain
    {
        private static volatile bool stopRequested;
        private static NdisRealtimeCapture capture;

        private static int Main(string[] args)
        {
            if (HasArgument(args, "--selftest"))
            {
                return RunSelfTest();
            }

            int seconds = ReadInt(args, "--seconds", 60);
            int interval = ReadInt(args, "--interval", 1);
            string jsonPath = ReadArgument(args, "--json");
            string snapshotPath = ReadArgument(args, "--snapshots");
            int[] physicalIndexes = ReadIndexes(ReadArgument(args, "--physical"));

            NdisTrafficCounter counter = new NdisTrafficCounter(physicalIndexes);
            Console.WriteLine("Physische Adapter (IfIndex): " + (physicalIndexes.Length == 0 ? "alle" : Join(physicalIndexes)));
            foreach (string line in counter.DescribeLocalNetworks())
            {
                Console.WriteLine("  lokal: " + line);
            }

            if (snapshotPath != null)
            {
                File.WriteAllText(snapshotPath, string.Empty, new UTF8Encoding(false));
            }

            string sessionName = "TrafficViewNdisRealtime-" + Process.GetCurrentProcess().Id;
            try
            {
                capture = new NdisRealtimeCapture(counter, sessionName);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Echtzeit-Sitzung konnte nicht gestartet werden: " + ex.Message);
                Console.Error.WriteLine("Administratorrechte erforderlich.");
                return 2;
            }

            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("BEREIT " + sessionName);

            ConsoleCancelEventHandler cancelHandler = delegate(object sender, ConsoleCancelEventArgs e)
            {
                e.Cancel = true;
                stopRequested = true;
            };
            Console.CancelKeyPress += cancelHandler;

            Process process = Process.GetCurrentProcess();
            DateTime startUtc = DateTime.UtcNow;
            Stopwatch stopwatch = Stopwatch.StartNew();
            long lastIntranetDown = 0L;
            long lastIntranetUp = 0L;
            long lastInternetDown = 0L;
            long lastInternetUp = 0L;
            long maxWorkingSet = process.WorkingSet64;

            while (!stopRequested && stopwatch.Elapsed.TotalSeconds < seconds)
            {
                Thread.Sleep(Math.Max(1, interval) * 1000);

                counter.ResetDedupeWindow();
                process.Refresh();
                if (process.WorkingSet64 > maxWorkingSet)
                {
                    maxWorkingSet = process.WorkingSet64;
                }

                long intranetDown = counter.IntranetDownloadBytes;
                long intranetUp = counter.IntranetUploadBytes;
                long internetDown = counter.InternetDownloadBytes;
                long internetUp = counter.InternetUploadBytes;
                long lost = capture.EventsLost;
                long cpuMs = (long)process.TotalProcessorTime.TotalMilliseconds;

                Console.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0:yyyy-MM-ddTHH:mm:ss} Intranet DL {1}/s UL {2}/s | Internet DL {3}/s UL {4}/s | verloren {5}",
                    DateTime.Now,
                    FormatBytes(intranetDown - lastIntranetDown),
                    FormatBytes(intranetUp - lastIntranetUp),
                    FormatBytes(internetDown - lastInternetDown),
                    FormatBytes(internetUp - lastInternetUp),
                    lost));

                if (snapshotPath != null)
                {
                    string line = string.Format(
                        CultureInfo.InvariantCulture,
                        "{0},{1},{2},{3},{4},{5},{6}",
                        ToEpochMilliseconds(DateTime.UtcNow),
                        intranetDown, intranetUp, internetDown, internetUp, lost, cpuMs);
                    File.AppendAllText(snapshotPath, line + Environment.NewLine, new UTF8Encoding(false));
                }

                lastIntranetDown = intranetDown;
                lastIntranetUp = intranetUp;
                lastInternetDown = internetDown;
                lastInternetUp = internetUp;
            }

            process.Refresh();
            if (process.WorkingSet64 > maxWorkingSet)
            {
                maxWorkingSet = process.WorkingSet64;
            }

            long cpuTotalMs = (long)process.TotalProcessorTime.TotalMilliseconds;
            int eventsLost = capture.EventsLost;
            capture.Dispose();
            long eventCount = capture.EventCount;
            long allEvents = capture.AllEvents;
            long frameEvents = capture.FrameEvents;
            capture = null;
            stopwatch.Stop();

            Console.WriteLine();
            Console.WriteLine("Ergebnis (Bytes, Frame-Laenge):");
            Console.WriteLine("  Intranet Download: " + counter.IntranetDownloadBytes.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Intranet Upload:   " + counter.IntranetUploadBytes.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Internet Download: " + counter.InternetDownloadBytes.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Internet Upload:   " + counter.InternetUploadBytes.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Pakete: " + counter.TotalPackets.ToString(CultureInfo.InvariantCulture) +
                " (Intranet " + counter.IntranetPackets.ToString(CultureInfo.InvariantCulture) +
                ", Internet " + counter.InternetPackets.ToString(CultureInfo.InvariantCulture) +
                "), Duplikate " + counter.DuplicatePackets.ToString(CultureInfo.InvariantCulture) +
                ", lokal-lokal " + counter.LocalInternalPackets.ToString(CultureInfo.InvariantCulture) +
                ", unbekannt " + counter.UnknownPackets.ToString(CultureInfo.InvariantCulture) +
                ", zu gross " + counter.OversizedFragments.ToString(CultureInfo.InvariantCulture) +
                ", IPv4 " + counter.Ipv4Packets.ToString(CultureInfo.InvariantCulture) +
                ", IPv6 " + counter.Ipv6Packets.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  ETW-Events: " + eventCount.ToString(CultureInfo.InvariantCulture) +
                ", alle " + allEvents.ToString(CultureInfo.InvariantCulture) +
                ", mit Frame " + frameEvents.ToString(CultureInfo.InvariantCulture) +
                ", verloren: " + eventsLost.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  CPU: " + cpuTotalMs.ToString(CultureInfo.InvariantCulture) + " ms, RAM: " +
                FormatBytes(process.WorkingSet64) + " (max " + FormatBytes(maxWorkingSet) + ")");

            if (jsonPath != null)
            {
                StringBuilder builder = new StringBuilder();
                builder.AppendLine("{");
                builder.AppendLine("  \"startUtc\": \"" + startUtc.ToString("o", CultureInfo.InvariantCulture) + "\",");
                builder.AppendLine("  \"durationSeconds\": " + stopwatch.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"intranetDownloadBytes\": " + counter.IntranetDownloadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"intranetUploadBytes\": " + counter.IntranetUploadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"internetDownloadBytes\": " + counter.InternetDownloadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"internetUploadBytes\": " + counter.InternetUploadBytes.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"intranetPackets\": " + counter.IntranetPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"internetPackets\": " + counter.InternetPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"totalPackets\": " + counter.TotalPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"duplicatePackets\": " + counter.DuplicatePackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"localInternalPackets\": " + counter.LocalInternalPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"unknownPackets\": " + counter.UnknownPackets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"oversizedFragments\": " + counter.OversizedFragments.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"ipv4Packets\": " + counter.Ipv4Packets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"ipv6Packets\": " + counter.Ipv6Packets.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"events\": " + eventCount.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"eventsLost\": " + eventsLost.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"cpuMilliseconds\": " + cpuTotalMs.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"workingSetBytes\": " + process.WorkingSet64.ToString(CultureInfo.InvariantCulture) + ",");
                builder.AppendLine("  \"peakWorkingSetBytes\": " + maxWorkingSet.ToString(CultureInfo.InvariantCulture));
                builder.AppendLine("}");
                File.WriteAllText(jsonPath, builder.ToString(), new UTF8Encoding(false));
            }

            return 0;
        }


        private static int RunSelfTest()
        {
            byte[] ipv6Source = new byte[] { 0x20, 0x01, 0x0d, 0xb8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 };
            byte[] ipv6Destination = new byte[] { 0x20, 0x01, 0x0d, 0xb8, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2 };
            byte[] ethernet = BuildEthernet(0x86DD, BuildIpv6(ipv6Source, ipv6Destination));
            IPAddress source;
            IPAddress destination;
            bool ethernetOk = NdisPacketParser.TryGetEndpoints(ethernet, out source, out destination) &&
                source.Equals(new IPAddress(ipv6Source)) && destination.Equals(new IPAddress(ipv6Destination));

            byte[] wifi = Build80211(BuildEthernet(0x86DD, BuildIpv6(ipv6Source, ipv6Destination)));
            bool retry;
            ulong sequenceKey;
            byte[] converted = NdisPacketParser.Convert80211(wifi, out retry, out sequenceKey);
            bool wifiOk = converted != null &&
                NdisPacketParser.TryGetEndpoints(converted, out source, out destination) &&
                source.Equals(new IPAddress(ipv6Source));

            byte[] ipv4Frame = BuildEthernet(0x0800, BuildIpv4(new byte[] { 192, 168, 1, 33 }, new byte[] { 192, 168, 1, 31 }));
            bool ipv4Ok = NdisPacketParser.TryGetEndpoints(ipv4Frame, out source, out destination) &&
                source.Equals(IPAddress.Parse("192.168.1.33")) && destination.Equals(IPAddress.Parse("192.168.1.31"));

            Console.WriteLine("Selbsttest Ethernet/IPv6: " + (ethernetOk ? "OK" : "FEHLER"));
            Console.WriteLine("Selbsttest 802.11/IPv6:    " + (wifiOk ? "OK" : "FEHLER"));
            Console.WriteLine("Selbsttest Ethernet/IPv4: " + (ipv4Ok ? "OK" : "FEHLER"));
            return (ethernetOk && wifiOk && ipv4Ok) ? 0 : 1;
        }

        private static byte[] BuildEthernet(int etherType, byte[] payload)
        {
            byte[] frame = new byte[14 + payload.Length];
            frame[0] = 0x00; frame[1] = 0x11; frame[2] = 0x22; frame[3] = 0x33; frame[4] = 0x44; frame[5] = 0x55;
            frame[6] = 0x66; frame[7] = 0x77; frame[8] = 0x88; frame[9] = 0x99; frame[10] = 0xAA; frame[11] = 0xBB;
            frame[12] = (byte)(etherType >> 8);
            frame[13] = (byte)(etherType & 0xFF);
            Array.Copy(payload, 0, frame, 14, payload.Length);
            return frame;
        }

        private static byte[] BuildIpv6(byte[] source, byte[] destination)
        {
            byte[] packet = new byte[48];
            packet[0] = 0x60;
            packet[4] = 0x00; packet[5] = 0x08;
            packet[6] = 17;
            packet[7] = 64;
            Array.Copy(source, 0, packet, 8, 16);
            Array.Copy(destination, 0, packet, 24, 16);
            return packet;
        }

        private static byte[] BuildIpv4(byte[] source, byte[] destination)
        {
            byte[] packet = new byte[28];
            packet[0] = 0x45;
            packet[2] = 0x00; packet[3] = 0x1C;
            packet[8] = 64;
            packet[9] = 17;
            Array.Copy(source, 0, packet, 12, 4);
            Array.Copy(destination, 0, packet, 16, 4);
            return packet;
        }

        private static byte[] Build80211(byte[] ethernet)
        {
            // 24-Byte-Datenframe (ToDS) + LLC/SNAP + Nutzlast.
            int payloadLength = ethernet.Length - 14;
            byte[] frame = new byte[24 + 8 + payloadLength];
            frame[0] = 0x08;
            frame[1] = 0x01;
            frame[22] = 0x10;
            frame[23] = 0x00;
            frame[24] = 0xAA; frame[25] = 0xAA; frame[26] = 0x03;
            frame[30] = ethernet[12];
            frame[31] = ethernet[13];
            Array.Copy(ethernet, 14, frame, 32, payloadLength);
            return frame;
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
        private static long ToEpochMilliseconds(DateTime utc)
        {
            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            return (long)(utc - epoch).TotalMilliseconds;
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

        private static string Join(int[] values)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < values.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(values[i].ToString(CultureInfo.InvariantCulture));
            }

            return builder.ToString();
        }

        private static int[] ReadIndexes(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return new int[0];
            }

            string[] parts = value.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            int[] result = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                result[i] = int.Parse(parts[i].Trim(), CultureInfo.InvariantCulture);
            }

            return result;
        }

        private static int ReadInt(string[] args, string name, int fallback)
        {
            string value = ReadArgument(args, name);
            int parsed;
            if (value != null && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return parsed;
            }

            return fallback;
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








