using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace TrafficClassificationPrototype
{
    internal sealed class TrafficCounters
    {
        private static readonly string[] ScopeNames = new string[]
        {
            "Loopback",
            "Intranet",
            "Internet",
            "Nicht zuordenbar"
        };

        private readonly long[] downloadBytes = new long[4];
        private readonly long[] uploadBytes = new long[4];
        private readonly long[] downloadPackets = new long[4];
        private readonly long[] uploadPackets = new long[4];
        private readonly long[] lastDownloadBytes = new long[4];
        private readonly long[] vpnDownloadBytes = new long[4];
        private readonly long[] vpnUploadBytes = new long[4];
        private readonly long[] lastUploadBytes = new long[4];
        private DateTime lastRateUtc = DateTime.MinValue;
        private double[] downloadRate = new double[4];
        private double[] uploadRate = new double[4];

        internal void Add(TrafficScope scope, bool isUpload, int bytes)
        {
            Add(scope, isUpload, bytes, false);
        }

        internal void Add(TrafficScope scope, bool isUpload, int bytes, bool isVpnPath)
        {
            int index = (int)scope;
            if (index < 0 || index >= 4 || bytes <= 0)
            {
                return;
            }

            if (isUpload)
            {
                this.uploadBytes[index] += bytes;
                this.uploadPackets[index]++;
                if (isVpnPath)
                {
                    this.vpnUploadBytes[index] += bytes;
                }
            }
            else
            {
                this.downloadBytes[index] += bytes;
                this.downloadPackets[index]++;
                if (isVpnPath)
                {
                    this.vpnDownloadBytes[index] += bytes;
                }
            }
        }

        internal long VpnDownloadFor(TrafficScope scope)
        {
            return this.vpnDownloadBytes[(int)scope];
        }

        internal long VpnUploadFor(TrafficScope scope)
        {
            return this.vpnUploadBytes[(int)scope];
        }

        internal long VpnDownloadTotal
        {
            get { return Sum(this.vpnDownloadBytes); }
        }

        internal long VpnUploadTotal
        {
            get { return Sum(this.vpnUploadBytes); }
        }

        internal void UpdateRates(DateTime nowUtc)
        {
            if (this.lastRateUtc == DateTime.MinValue)
            {
                this.lastRateUtc = nowUtc;
                return;
            }

            double seconds = (nowUtc - this.lastRateUtc).TotalSeconds;
            if (seconds <= 0D)
            {
                return;
            }

            for (int i = 0; i < 4; i++)
            {
                this.downloadRate[i] = Math.Max(0D, (this.downloadBytes[i] - this.lastDownloadBytes[i]) / seconds);
                this.uploadRate[i] = Math.Max(0D, (this.uploadBytes[i] - this.lastUploadBytes[i]) / seconds);
                this.lastDownloadBytes[i] = this.downloadBytes[i];
                this.lastUploadBytes[i] = this.uploadBytes[i];
            }

            this.lastRateUtc = nowUtc;
        }

        internal long DownloadTotal
        {
            get { return Sum(this.downloadBytes); }
        }

        internal long UploadTotal
        {
            get { return Sum(this.uploadBytes); }
        }

        internal long DownloadFor(TrafficScope scope)
        {
            return this.downloadBytes[(int)scope];
        }

        internal long UploadFor(TrafficScope scope)
        {
            return this.uploadBytes[(int)scope];
        }

        internal long DownloadPacketsFor(TrafficScope scope)
        {
            return this.downloadPackets[(int)scope];
        }

        internal long UploadPacketsFor(TrafficScope scope)
        {
            return this.uploadPackets[(int)scope];
        }

        internal long PacketsFor(TrafficScope scope)
        {
            return this.downloadPackets[(int)scope] + this.uploadPackets[(int)scope];
        }

        internal void Print(TextWriter writer)
        {
            writer.WriteLine();
            writer.WriteLine("Kategorie            Download/s      Upload/s     Download ges.      Upload ges.      Pakete");
            writer.WriteLine("------------------------------------------------------------------------------------------------");
            for (int i = 0; i < 4; i++)
            {
                writer.WriteLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0,-18} {1,12} {2,13} {3,17} {4,16} {5,10}",
                    ScopeNames[i],
                    FormatRate(this.downloadRate[i]),
                    FormatRate(this.uploadRate[i]),
                    FormatBytes(this.downloadBytes[i]),
                    FormatBytes(this.uploadBytes[i]),
                    (this.downloadPackets[i] + this.uploadPackets[i]).ToString(CultureInfo.InvariantCulture)));
            }

            writer.WriteLine("------------------------------------------------------------------------------------------------");
            writer.WriteLine(string.Format(
                CultureInfo.InvariantCulture,
                "{0,-18} {1,12} {2,13} {3,17} {4,16} {5,10}",
                "Gesamt",
                FormatRate(Sum(this.downloadRate)),
                FormatRate(Sum(this.uploadRate)),
                FormatBytes(this.DownloadTotal),
                FormatBytes(this.UploadTotal),
                (Sum(this.downloadPackets) + Sum(this.uploadPackets)).ToString(CultureInfo.InvariantCulture)));
            writer.WriteLine();
            writer.WriteLine();
            writer.WriteLine("Davon ueber VPN: Download " + FormatBytes(this.VpnDownloadTotal) +
                ", Upload " + FormatBytes(this.VpnUploadTotal));
            writer.WriteLine("Hinweis: 'Gesamt' enthaelt Loopback. Loopback verlaesst den PC nicht und ist weder Intranet noch Internet.");
            writer.WriteLine("        VPN-Anteile sind in ihrer Kategorie enthalten (Ziel bleibt extern).");        }

        internal void WriteCsv(string path)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Kategorie;DownloadBytes;UploadBytes;DownloadPakete;UploadPakete;DownloadRate;UploadRate");
            for (int i = 0; i < 4; i++)
            {
                builder.AppendLine(string.Format(
                    CultureInfo.InvariantCulture,
                    "{0};{1};{2};{3};{4};{5:0.0};{6:0.0}",
                    ScopeNames[i],
                    this.downloadBytes[i],
                    this.uploadBytes[i],
                    this.downloadPackets[i],
                    this.uploadPackets[i],
                    this.downloadRate[i],
                    this.uploadRate[i]));
            }

            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
        }

        private static long Sum(long[] values)
        {
            long total = 0L;
            for (int i = 0; i < values.Length; i++)
            {
                if (total > long.MaxValue - values[i])
                {
                    return long.MaxValue;
                }

                total += values[i];
            }

            return total;
        }

        private static double Sum(double[] values)
        {
            double total = 0D;
            for (int i = 0; i < values.Length; i++)
            {
                total += values[i];
            }

            return total;
        }

        internal static string FormatBytes(long bytes)
        {
            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double value = Math.Max(0L, bytes);
            int unit = 0;
            while (value >= 1024D && unit < units.Length - 1)
            {
                value /= 1024D;
                unit++;
            }

            return string.Format(CultureInfo.InvariantCulture, "{0:0.0} {1}", value, units[unit]);
        }

        internal static string FormatRate(double bytesPerSecond)
        {
            return FormatBytes((long)Math.Round(Math.Max(0D, bytesPerSecond))) + "/s";
        }
    }

    /// <summary>
    /// Unabhaengige Referenz: Summen der Netzwerkkartenzaehler (alle aktiven Adapter).
    /// </summary>
    internal sealed class ReferenceCounters
    {
        private long lastReceived;
        private long lastSent;
        private DateTime lastSampleUtc = DateTime.MinValue;
        private double receiveRate;
        private double sendRate;

        internal long TotalReceived { get; private set; }
        internal long TotalSent { get; private set; }

        internal void Sample(DateTime nowUtc)
        {
            long received = 0L;
            long sent = 0L;

            System.Net.NetworkInformation.NetworkInterface[] adapters =
                System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces();
            for (int i = 0; i < adapters.Length; i++)
            {
                if (adapters[i].OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up ||
                    adapters[i].NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback)
                {
                    continue;
                }

                try
                {
                    System.Net.NetworkInformation.IPv4InterfaceStatistics statistics = adapters[i].GetIPv4Statistics();
                    received += statistics.BytesReceived;
                    sent += statistics.BytesSent;
                }
                catch (System.Net.NetworkInformation.NetworkInformationException)
                {
                }
            }

            this.TotalReceived = received;
            this.TotalSent = sent;

            if (this.lastSampleUtc != DateTime.MinValue)
            {
                double seconds = (nowUtc - this.lastSampleUtc).TotalSeconds;
                if (seconds > 0D)
                {
                    this.receiveRate = Math.Max(0D, (received - this.lastReceived) / seconds);
                    this.sendRate = Math.Max(0D, (sent - this.lastSent) / seconds);
                }
            }

            this.lastReceived = received;
            this.lastSent = sent;
            this.lastSampleUtc = nowUtc;
        }

        internal void Print(TextWriter writer)
        {
            writer.WriteLine();
            writer.WriteLine("Referenz (Netzwerkkartenzaehler, alle aktiven Adapter):");
            writer.WriteLine("  Empfangen gesamt: " + TrafficCounters.FormatBytes(this.TotalReceived) +
                "   Rate: " + TrafficCounters.FormatRate(this.receiveRate));
            writer.WriteLine("  Gesendet gesamt:  " + TrafficCounters.FormatBytes(this.TotalSent) +
                "   Rate: " + TrafficCounters.FormatRate(this.sendRate));
            writer.WriteLine("  Hinweis: Die Kartenzaehler enthalten Protokoll-Overhead und alle Protokolle,");
            writer.WriteLine("  die ETW-Auswertung zaehlt Nutzlastgroessen aus TCP/UDP-Ereignissen.");
        }
    }
}





