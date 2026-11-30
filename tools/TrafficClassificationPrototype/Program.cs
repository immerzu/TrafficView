using System.Runtime.InteropServices;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;

namespace TrafficClassificationPrototype
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            Console.OutputEncoding = Encoding.UTF8;
            try
            {
                if (HasArgument(args, "--selftest"))
                {
                    return RunSelfTest();
                }

                if (HasArgument(args, "--help") || args.Length == 0)
                {
                    PrintUsage();
                    return 0;
                }

                if (HasArgument(args, "--dump-layout"))
                {
                    DumpLayout();
                    return 0;
                }

                if (HasArgument(args, "--realtime"))
                {
                    return RunRealtime(args);
                }

                if (HasArgument(args, "--collect"))
                {
                    return RunCollect(args);
                }

                PrintUsage();
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Fehler: " + ex.Message);
                return 3;
            }
        }

        private static void PrintUsage()
        {
            Console.WriteLine("TrafficClassificationPrototype — Machbarkeitsprototyp");
            Console.WriteLine();
            Console.WriteLine("  --selftest                 Klassifizierung und XML-Auswertung ohne ETW pruefen");
            Console.WriteLine("  --realtime --seconds N     Echtzeit-ETW, N Sekunden, nur Intranet/Internet");
            Console.WriteLine("  --collect --seconds N      ETW ueber logman/tracerpt, N Sekunden, auswerten");
            Console.WriteLine("  --csv <pfad>               Ergebnis als CSV schreiben");
            Console.WriteLine("  --help                     diese Hilfe");
            Console.WriteLine();
            Console.WriteLine("ETW (Microsoft-Windows-Kernel-Network) erfordert Administratorrechte.");
            Console.WriteLine("Ohne Administratorrechte ist nur --selftest moeglich.");
        }

        /// <summary>
        /// Echtzeitmessung (TV-NET-003): zwei Kategorien, Loopback ausgeschlossen,
        /// VPN-Huelle verworfen, Messverluste aus der Sitzung.
        /// </summary>
        private static void DumpLayout()
        {
            Console.WriteLine("EVENT_TRACE_PROPERTIES = " + Marshal.SizeOf(typeof(RealtimeEtwSession.EVENT_TRACE_PROPERTIES)));
            Console.WriteLine("EVENT_TRACE_LOGFILE    = " + Marshal.SizeOf(typeof(RealtimeEtwSession.EVENT_TRACE_LOGFILE)));
            Console.WriteLine("TRACE_LOGFILE_HEADER   = " + Marshal.SizeOf(typeof(RealtimeEtwSession.TRACE_LOGFILE_HEADER)));
            Console.WriteLine("TIME_ZONE_INFORMATION  = " + Marshal.SizeOf(typeof(RealtimeEtwSession.TIME_ZONE_INFORMATION)));
            Console.WriteLine("EVENT_TRACE            = " + Marshal.SizeOf(typeof(RealtimeEtwSession.EVENT_TRACE)));
            Console.WriteLine("EVENT_RECORD           = " + Marshal.SizeOf(typeof(RealtimeEtwSession.EVENT_RECORD)));
        }

        private static int RunRealtime(string[] args)
        {
            int seconds = ReadIntArgument(args, "--seconds", 15);
            string csvPath = ReadStringArgument(args, "--csv");
            string jsonPath = ReadStringArgument(args, "--json");

            Console.WriteLine("TrafficClassificationPrototype (Echtzeit)");
            Console.WriteLine("Administratorrechte: " + (EtwCollector.IsAdministrator() ? "ja" : "nein"));
            if (!EtwCollector.IsAdministrator())
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("ETW-Kernelprovider koennen ohne Administratorrechte nicht gestartet werden.");
                return 2;
            }

            NetworkClassifier classifier = new NetworkClassifier();
            bool fullTunnel = classifier.IsFullTunnelActive();
            Console.WriteLine("Volltunnel aktiv: " + (fullTunnel ? "ja" : "nein"));
            Console.WriteLine("Lokale Netze:");
            Console.Write(classifier.DescribeLocalNetworks());

            TrafficCounters counters = new TrafficCounters();
            ReferenceCounters reference = new ReferenceCounters();
            reference.Sample(DateTime.UtcNow);

            long loopbackDropped = 0L;
            long tunnelDropped = 0L;
            long unknownDropped = 0L;
            long counted = 0L;

            RealtimeEtwSession session = new RealtimeEtwSession();
            string error;
            Console.WriteLine();
            Console.WriteLine("Starte Echtzeit-ETW fuer " + seconds.ToString(CultureInfo.InvariantCulture) + " Sekunden ...");

            System.Diagnostics.Process currentProcess = System.Diagnostics.Process.GetCurrentProcess();
            TimeSpan cpuBefore = currentProcess.TotalProcessorTime;
            DateTime startUtc = DateTime.UtcNow;

            try
            {
                if (!session.Start(out error))
                {
                    Console.Error.WriteLine("Echtzeit-ETW konnte nicht gestartet werden: " + error);
                    return 4;
                }

                System.Threading.Thread.Sleep(Math.Max(1, seconds) * 1000);
            }
            finally
            {
                session.Stop();
            }

            DateTime endUtc = DateTime.UtcNow;
            TimeSpan cpuAfter = currentProcess.TotalProcessorTime;
            currentProcess.Refresh();

            List<RealtimeEtwSession.NetworkRecord> records = session.Records;
            for (int i = 0; i < records.Count; i++)
            {
                RealtimeEtwSession.NetworkRecord record = records[i];
                bool isUpload = record.EventId == 10 || record.EventId == 26 || record.EventId == 42 || record.EventId == 58;
                IPAddress source = new IPAddress(record.SourceAddress);
                IPAddress destination = new IPAddress(record.DestinationAddress);
                IPAddress local = isUpload ? source : destination;
                IPAddress remote = isUpload ? destination : source;

                if (!classifier.IsLocalAddress(local) && classifier.IsLocalAddress(remote))
                {
                    IPAddress swap = local;
                    local = remote;
                    remote = swap;
                }

                if (IPAddress.IsLoopback(local) || IPAddress.IsLoopback(remote) || classifier.IsTunnelAddress(local) == false && classifier.IsLocalAddress(local) == false)
                {
                    // Loopback und fremde lokale Adressen (z. B. Server-Seite) werden nicht
                    // als eigene Messung gezaehlt.
                    loopbackDropped++;
                    continue;
                }

                string detail;
                TrafficScope scope = classifier.Classify(remote, out detail);
                if (scope == TrafficScope.Loopback)
                {
                    loopbackDropped++;
                    continue;
                }

                // Bei aktivem Volltunnel ist die physische Ebene die verschluesselte Huelle.
                if (fullTunnel && classifier.IsPhysicalAddress(local) && scope == TrafficScope.Internet)
                {
                    tunnelDropped++;
                    continue;
                }

                if (scope == TrafficScope.Unknown)
                {
                    unknownDropped++;
                    continue;
                }

                counters.Add(scope, isUpload, record.Size);
                counted++;
            }

            double duration = Math.Max(0.001D, (endUtc - startUtc).TotalSeconds);
            long intranetDownload = counters.DownloadFor(TrafficScope.Intranet);
            long intranetUpload = counters.UploadFor(TrafficScope.Intranet);
            long internetDownload = counters.DownloadFor(TrafficScope.Internet);
            long internetUpload = counters.UploadFor(TrafficScope.Internet);
            long vpnDownload = counters.VpnDownloadTotal;

            Console.WriteLine();
            Console.WriteLine("Kategorie      Download/s        Upload/s      Download ges.      Upload ges.");
            Console.WriteLine("-------------------------------------------------------------------------------");
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Intranet       {0,12}     {1,12}     {2,14}     {3,12}",
                TrafficCounters.FormatRate(intranetDownload / duration),
                TrafficCounters.FormatRate(intranetUpload / duration),
                TrafficCounters.FormatBytes(intranetDownload),
                TrafficCounters.FormatBytes(intranetUpload)));
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Internet       {0,12}     {1,12}     {2,14}     {3,12}",
                TrafficCounters.FormatRate(internetDownload / duration),
                TrafficCounters.FormatRate(internetUpload / duration),
                TrafficCounters.FormatBytes(internetDownload),
                TrafficCounters.FormatBytes(internetUpload)));
            Console.WriteLine("-------------------------------------------------------------------------------");
            Console.WriteLine(string.Format(CultureInfo.InvariantCulture,
                "Gesamt         {0,12}     {1,12}     {2,14}     {3,12}",
                TrafficCounters.FormatRate((intranetDownload + internetDownload) / duration),
                TrafficCounters.FormatRate((intranetUpload + internetUpload) / duration),
                TrafficCounters.FormatBytes(intranetDownload + internetDownload),
                TrafficCounters.FormatBytes(intranetUpload + internetUpload)));
            Console.WriteLine();
            Console.WriteLine("  davon Internet ueber VPN: " + TrafficCounters.FormatBytes(vpnDownload));
            Console.WriteLine("  Ereignisse gesamt: " + records.Count.ToString(CultureInfo.InvariantCulture) +
                ", gezaehlt: " + counted.ToString(CultureInfo.InvariantCulture) +
                ", Loopback verworfen: " + loopbackDropped.ToString(CultureInfo.InvariantCulture) +
                ", Tunnel-Huelle verworfen: " + tunnelDropped.ToString(CultureInfo.InvariantCulture) +
                ", unsicher: " + unknownDropped.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Ereignisverluste (EventsLost): " + session.EventsLost.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(session.LastError))
            {
                Console.WriteLine("  ETW-Fehler: " + session.LastError);
            }
            Console.WriteLine("  Messdauer: " + duration.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            Console.WriteLine("  CPU: " + Math.Round((cpuAfter - cpuBefore).TotalMilliseconds, 0).ToString(CultureInfo.InvariantCulture) +
                " ms, RAM Peak: " + Math.Round(currentProcess.PeakWorkingSet64 / (1024D * 1024D), 1).ToString(CultureInfo.InvariantCulture) + " MB");

            if (!string.IsNullOrWhiteSpace(jsonPath))
            {
                WriteRealtimeJson(jsonPath, duration, intranetDownload, intranetUpload, internetDownload, internetUpload,
                    vpnDownload, records.Count, counted, loopbackDropped, tunnelDropped, unknownDropped, session.EventsLost,
                    cpuAfter - cpuBefore, currentProcess.PeakWorkingSet64, fullTunnel);
                Console.WriteLine("JSON geschrieben: " + jsonPath);
            }

            if (!string.IsNullOrWhiteSpace(csvPath))
            {
                WriteRealtimeCsv(csvPath, intranetDownload, intranetUpload, internetDownload, internetUpload);
                Console.WriteLine("CSV geschrieben: " + csvPath);
            }

            session.Dispose();
            return 0;
        }

        private static void WriteRealtimeJson(
            string path, double duration,
            long intranetDownload, long intranetUpload, long internetDownload, long internetUpload,
            long vpnDownload, int events, long counted, long loopbackDropped, long tunnelDropped, long unknownDropped,
            long eventsLost, TimeSpan cpu, long peakWorkingSet, bool fullTunnel)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("{");
            builder.AppendLine("  \"durationSeconds\": " + duration.ToString("0.0", CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"fullTunnel\": " + (fullTunnel ? "true" : "false") + ",");
            builder.AppendLine("  \"intranet\": { \"downloadBytes\": " + intranetDownload.ToString(CultureInfo.InvariantCulture) +
                ", \"uploadBytes\": " + intranetUpload.ToString(CultureInfo.InvariantCulture) + " },");
            builder.AppendLine("  \"internet\": { \"downloadBytes\": " + internetDownload.ToString(CultureInfo.InvariantCulture) +
                ", \"uploadBytes\": " + internetUpload.ToString(CultureInfo.InvariantCulture) + " },");
            builder.AppendLine("  \"vpnInternetDownloadBytes\": " + vpnDownload.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"events\": " + events.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"counted\": " + counted.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"loopbackDropped\": " + loopbackDropped.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"tunnelDropped\": " + tunnelDropped.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"unknownDropped\": " + unknownDropped.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"eventsLost\": " + eventsLost.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"cpuMilliseconds\": " + Math.Round(cpu.TotalMilliseconds, 0).ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"peakWorkingSetBytes\": " + peakWorkingSet.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("}");
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
        }

        private static void WriteRealtimeCsv(string path, long intranetDownload, long intranetUpload, long internetDownload, long internetUpload)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Kategorie;DownloadBytes;UploadBytes");
            builder.AppendLine("Intranet;" + intranetDownload.ToString(CultureInfo.InvariantCulture) + ";" + intranetUpload.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("Internet;" + internetDownload.ToString(CultureInfo.InvariantCulture) + ";" + internetUpload.ToString(CultureInfo.InvariantCulture));
            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
        }

        private static int RunCollect(string[] args)
        {
            int seconds = ReadIntArgument(args, "--seconds", 10);
            string csvPath = ReadStringArgument(args, "--csv");
            string jsonPath = ReadStringArgument(args, "--json");

            Console.WriteLine("TrafficClassificationPrototype");
            Console.WriteLine("Administratorrechte: " + (EtwCollector.IsAdministrator() ? "ja" : "nein"));
            if (!EtwCollector.IsAdministrator())
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("ETW-Kernelprovider koennen ohne Administratorrechte nicht gestartet werden.");
                Console.Error.WriteLine("Starte die Konsole als Administrator oder nutze --selftest.");
                return 2;
            }

            NetworkClassifier classifier = new NetworkClassifier();
            Console.WriteLine("Lokale Netze:");
            Console.Write(classifier.DescribeLocalNetworks());

            ReferenceCounters reference = new ReferenceCounters();
            reference.Sample(DateTime.UtcNow);

            string workDirectory = Path.Combine(Path.GetTempPath(), "TrafficClassificationPrototype");
            Directory.CreateDirectory(workDirectory);

            EtwCollector collector = new EtwCollector();
            string error;
            Console.WriteLine();
            Console.WriteLine("Sammle " + seconds.ToString(CultureInfo.InvariantCulture) + " Sekunden ...");
            EtwCollector.CollectionResult collection = collector.Collect(seconds, workDirectory, out error);
            if (collection == null)
            {
                Console.Error.WriteLine("Erfassung fehlgeschlagen: " + error);
                return 4;
            }

            List<EtwCollector.CollectedEvent> events = EtwCollector.ParseTraceXml(collection.XmlPath);
            TrafficCounters counters = new TrafficCounters();
            int unknownRoutes = 0;
            int loopbackDropped = 0;
            int tunnelDropped = 0;
            bool fullTunnel = classifier.IsFullTunnelActive();

            for (int i = 0; i < events.Count; i++)
            {
                EtwCollector.CollectedEvent item = events[i];
                IPAddress firstAddress = item.LocalAddress;
                IPAddress secondAddress = item.RemoteAddress;
                bool firstIsLocal = classifier.IsLocalAddress(firstAddress);
                bool secondIsLocal = classifier.IsLocalAddress(secondAddress);
                IPAddress localAddress = firstIsLocal || !secondIsLocal ? firstAddress : secondAddress;
                IPAddress remoteAddress = localAddress.Equals(firstAddress) ? secondAddress : firstAddress;

                if (IPAddress.IsLoopback(localAddress) || IPAddress.IsLoopback(remoteAddress))
                {
                    loopbackDropped++;
                    continue;
                }

                string detail;
                TrafficScope scope = classifier.Classify(remoteAddress, out detail);
                if (scope == TrafficScope.Loopback)
                {
                    loopbackDropped++;
                    continue;
                }

                // Bei Volltunnel ist die physische Ebene die verschluesselte Huelle.
                if (fullTunnel && classifier.IsPhysicalAddress(localAddress) && scope == TrafficScope.Internet)
                {
                    tunnelDropped++;
                    continue;
                }

                if (scope == TrafficScope.Unknown)
                {
                    unknownRoutes++;
                    continue;
                }

                counters.Add(scope, item.IsUpload, item.Size, classifier.IsVpnRoute(remoteAddress));
            }

            DateTime now = DateTime.UtcNow;
            counters.UpdateRates(now);
            reference.Sample(now);

            counters.Print(Console.Out);
            reference.Print(Console.Out);
            Console.WriteLine();
            Console.WriteLine("ETW-Ereignisse (TCP/UDP Nutzlast): " + events.Count.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  davon ohne eindeutige Zuordnung: " + unknownRoutes.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Loopback verworfen: " + loopbackDropped.ToString(CultureInfo.InvariantCulture) +
                ", Tunnel-Huelle verworfen: " + tunnelDropped.ToString(CultureInfo.InvariantCulture));
            Console.WriteLine("  Auswertungsdatei: " + collection.XmlPath);
            Console.WriteLine("  Ereignisverluste: " + (collection.EventsLostKnown
                ? collection.EventsLost.ToString(CultureInfo.InvariantCulture) + " (" + collection.LossDetail + ")"
                : "nicht ausgewiesen (" + collection.LossDetail + ")"));
            Console.WriteLine("  Hinweis: Ereignisverluste werden von tracerpt nicht ausgewiesen;");
            Console.WriteLine("  die Differenz zu den Kartenzaehlern ist im Bericht dokumentiert.");

            if (!string.IsNullOrWhiteSpace(jsonPath))
            {
                WriteJson(jsonPath, seconds, events, unknownRoutes, collection, counters, reference, classifier);
                Console.WriteLine("JSON geschrieben: " + jsonPath);
            }

            if (!string.IsNullOrWhiteSpace(csvPath))
            {
                counters.WriteCsv(csvPath);
                Console.WriteLine("CSV geschrieben: " + csvPath);
            }

            return 0;
        }

        /// <summary>
        /// Bestimmt die Remote-Seite: Die lokale Adresse steht in einem der beiden
        /// Felder. Das ist robuster als die Annahme, dass daddr immer das Ziel ist.
        /// </summary>
        private static IPAddress ResolveRemoteAddress(NetworkClassifier classifier, IPAddress local, IPAddress remote)
        {
            bool localIsLocal = classifier.IsLocalAddress(local);
            bool remoteIsLocal = classifier.IsLocalAddress(remote);
            if (remoteIsLocal && !localIsLocal)
            {
                return local;
            }

            return remote;
        }

        private static void WriteJson(
            string path,
            int seconds,
            List<EtwCollector.CollectedEvent> events,
            int unknownRoutes,
            EtwCollector.CollectionResult collection,
            TrafficCounters counters,
            ReferenceCounters reference,
            NetworkClassifier classifier)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("{");
            builder.AppendLine("  \"durationSeconds\": " + seconds.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"events\": " + events.Count.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"unknownEvents\": " + unknownRoutes.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"eventsLostKnown\": " + (collection.EventsLostKnown ? "true" : "false") + ",");
            builder.AppendLine("  \"eventsLost\": " + collection.EventsLost.ToString(CultureInfo.InvariantCulture) + ",");
            builder.AppendLine("  \"lossDetail\": \"" + EscapeJson(collection.LossDetail) + "\",");
            builder.AppendLine("  \"categories\": [");
            TrafficScope[] scopes = new TrafficScope[] { TrafficScope.Loopback, TrafficScope.Intranet, TrafficScope.Internet, TrafficScope.Unknown };
            for (int i = 0; i < scopes.Length; i++)
            {
                TrafficScope scope = scopes[i];
                builder.AppendLine("    { \"name\": \"" + scope.ToString() + "\", " +
                    "\"downloadBytes\": " + counters.DownloadFor(scope).ToString(CultureInfo.InvariantCulture) + ", " +
                    "\"uploadBytes\": " + counters.UploadFor(scope).ToString(CultureInfo.InvariantCulture) + ", " +
                    "\"downloadPackets\": " + counters.DownloadPacketsFor(scope).ToString(CultureInfo.InvariantCulture) + ", " +
                    "\"uploadPackets\": " + counters.UploadPacketsFor(scope).ToString(CultureInfo.InvariantCulture) + " }" +
                    (i < scopes.Length - 1 ? "," : string.Empty));
            }

            builder.AppendLine("  ],");
            builder.AppendLine("  \"vpnCategories\": [");
            for (int i = 0; i < scopes.Length; i++)
            {
                TrafficScope scope = scopes[i];
                builder.AppendLine("    { \"name\": \"" + scope.ToString() + "\", " +
                    "\"downloadBytes\": " + counters.VpnDownloadFor(scope).ToString(CultureInfo.InvariantCulture) + ", " +
                    "\"uploadBytes\": " + counters.VpnUploadFor(scope).ToString(CultureInfo.InvariantCulture) + " }" +
                    (i < scopes.Length - 1 ? "," : string.Empty));
            }

            builder.AppendLine("  ],");
            builder.AppendLine("  \"vpn\": { \"downloadBytes\": " + counters.VpnDownloadTotal.ToString(CultureInfo.InvariantCulture) +
                ", \"uploadBytes\": " + counters.VpnUploadTotal.ToString(CultureInfo.InvariantCulture) + " },");
            builder.AppendLine("  \"reference\": { \"receivedBytes\": " + reference.TotalReceived.ToString(CultureInfo.InvariantCulture) +
                ", \"sentBytes\": " + reference.TotalSent.ToString(CultureInfo.InvariantCulture) + " },");
            builder.AppendLine("  \"localNetworks\": \"" + EscapeJson(classifier.DescribeLocalNetworks()) + "\"");
            builder.AppendLine("}");

            File.WriteAllText(path, builder.ToString(), new UTF8Encoding(false));
        }

        private static string EscapeJson(string value)
        {
            if (value == null)
            {
                return string.Empty;
            }

            return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", " ").Replace("\n", " ");
        }

        private static int RunSelfTest()
        {
            int failures = 0;
            Console.WriteLine("Selbsttest (ohne ETW)");
            Console.WriteLine();

            NetworkClassifier classifier = new NetworkClassifier();
            Console.WriteLine("Erkannte lokale Netze:");
            Console.Write(classifier.DescribeLocalNetworks());
            Console.WriteLine();

            failures += CheckScope(classifier, "127.0.0.1", TrafficScope.Loopback);
            failures += CheckScope(classifier, "::1", TrafficScope.Loopback);
            failures += CheckScope(classifier, "255.255.255.255", TrafficScope.Intranet);
            failures += CheckScope(classifier, "224.0.0.1", TrafficScope.Unknown);
            failures += CheckPrivateScope(classifier, "10.99.99.99");
            failures += CheckExternalScope(classifier, "8.8.8.8");
            failures += CheckExternalScope(classifier, "2001:4860:4860::8888");

            // Ein Ziel im eigenen Subnetz muss Intranet sein, sofern eines existiert.
            NetworkClassifier.LocalNetwork localNetwork = FindUsableLocalNetwork(classifier);
            if (localNetwork != null)
            {
                IPAddress neighbor = IncrementAddress(localNetwork.Address);
                failures += CheckScope(classifier, neighbor.ToString(), TrafficScope.Intranet);
            }
            else
            {
                Console.WriteLine("[SKIP] Kein aktives lokales Subnetz gefunden; Intranet-Ziel nicht geprueft.");
            }

            // XML-Auswertung mit synthetischen Ereignissen.
            string tempPath = Path.Combine(Path.GetTempPath(), "TrafficClassificationPrototype", "selftest.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(tempPath));
            File.WriteAllText(tempPath, BuildSampleXml(), new UTF8Encoding(false));
            List<EtwCollector.CollectedEvent> events = EtwCollector.ParseTraceXml(tempPath);
            failures += Check("XML: drei Nutzlast-Ereignisse, Retransmit verworfen", events.Count == 3, events.Count.ToString(CultureInfo.InvariantCulture));
            if (events.Count == 3)
            {
                failures += Check("XML: Download zuerst", !events[0].IsUpload, "IsUpload=" + events[0].IsUpload);
                failures += Check("XML: Upload-Richtung", events[1].IsUpload, "IsUpload=" + events[1].IsUpload);
                failures += Check("XML: IPv4-Adresse", events[0].RemoteAddress.ToString() == "8.8.8.8", events[0].RemoteAddress.ToString());
                failures += Check("XML: IPv6-Adresse", events[2].RemoteAddress.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6, events[2].RemoteAddress.ToString());
            }

            // Zaehler.
            TrafficCounters counters = new TrafficCounters();
            counters.Add(TrafficScope.Intranet, false, 1000);
            counters.Add(TrafficScope.Internet, true, 500);
            failures += Check("Zaehler Download", counters.DownloadFor(TrafficScope.Intranet) == 1000L, counters.DownloadFor(TrafficScope.Intranet).ToString(CultureInfo.InvariantCulture));
            failures += Check("Zaehler Upload", counters.UploadFor(TrafficScope.Internet) == 500L, counters.UploadFor(TrafficScope.Internet).ToString(CultureInfo.InvariantCulture));
            failures += Check("Zaehler Gesamt", counters.DownloadTotal + counters.UploadTotal == 1500L, (counters.DownloadTotal + counters.UploadTotal).ToString(CultureInfo.InvariantCulture));

            ReferenceCounters reference = new ReferenceCounters();
            reference.Sample(DateTime.UtcNow);
            reference.Print(Console.Out);

            using (System.Diagnostics.Process process = System.Diagnostics.Process.GetCurrentProcess())
            {
                Console.WriteLine("Ressourcen: PeakWorkingSet=" +
                    Math.Round(process.PeakWorkingSet64 / (1024D * 1024D), 1).ToString(CultureInfo.InvariantCulture) + " MB");
            }

            Console.WriteLine();
            if (failures == 0)
            {
                Console.WriteLine("Selbsttest bestanden.");
                return 0;
            }

            Console.WriteLine("Selbsttest fehlgeschlagen: " + failures.ToString(CultureInfo.InvariantCulture) + " Pruefung(en).");
            return 1;
        }

        private static NetworkClassifier.LocalNetwork FindUsableLocalNetwork(NetworkClassifier classifier)
        {
            return classifier.GetPrimaryLocalNetwork();
        }

        private static int CheckPrivateScope(NetworkClassifier classifier, string addressText)
        {
            IPAddress address = IPAddress.Parse(addressText);
            string detail;
            TrafficScope actual = classifier.Classify(address, out detail);
            bool vpn = classifier.IsVpnRoute(address);
            TrafficScope expected = vpn ? TrafficScope.Internet : TrafficScope.Unknown;
            return Check(
                "Klassifizierung " + addressText + " -> " + expected + (vpn ? " (VPN aktiv)" : " (ohne VPN)"),
                actual == expected,
                actual.ToString() + " (" + detail + ")");
        }

        private static int CheckExternalScope(NetworkClassifier classifier, string addressText)
        {
            IPAddress address = IPAddress.Parse(addressText);
            string detail;
            TrafficScope actual = classifier.Classify(address, out detail);
            bool vpn = classifier.IsVpnRoute(address);
            TrafficScope expected = TrafficScope.Internet;
            return Check(
                "Klassifizierung " + addressText + " -> " + expected + (vpn ? " (VPN aktiv)" : " (ohne VPN)"),
                actual == expected,
                actual.ToString() + " (" + detail + ")");
        }

        private static int CheckScope(NetworkClassifier classifier, string addressText, TrafficScope expected)
        {
            IPAddress address = IPAddress.Parse(addressText);
            string detail;
            TrafficScope actual = classifier.Classify(address, out detail);
            return Check("Klassifizierung " + addressText + " -> " + expected, actual == expected,
                actual.ToString() + " (" + detail + ")");
        }

        private static int Check(string name, bool condition, string actual)
        {
            Console.WriteLine((condition ? "[OK]   " : "[FAIL] ") + name + "  [" + actual + "]");
            return condition ? 0 : 1;
        }

        private static string BuildSampleXml()
        {
            return @"<?xml version=""1.0"" encoding=""utf-8""?>
<Events>
  <Event xmlns=""http://schemas.microsoft.com/win/2004/08/events/event"">
    <System><Provider Name=""Microsoft-Windows-Kernel-Network""/><EventID>11</EventID><TimeCreated SystemTime=""2026-11-30T10:00:00.0000000Z""/></System>
    <EventData><Data Name=""PID"">1234</Data><Data Name=""size"">1000</Data><Data Name=""daddr"">192.168.1.10</Data><Data Name=""saddr"">8.8.8.8</Data><Data Name=""dport"">443</Data><Data Name=""sport"">50000</Data></EventData>
  </Event>
  <Event xmlns=""http://schemas.microsoft.com/win/2004/08/events/event"">
    <System><Provider Name=""Microsoft-Windows-Kernel-Network""/><EventID>10</EventID><TimeCreated SystemTime=""2026-11-30T10:00:01.0000000Z""/></System>
    <EventData><Data Name=""PID"">1234</Data><Data Name=""size"">500</Data><Data Name=""daddr"">8.8.8.8</Data><Data Name=""saddr"">192.168.1.10</Data><Data Name=""dport"">443</Data><Data Name=""sport"">50001</Data></EventData>
  </Event>
  <Event xmlns=""http://schemas.microsoft.com/win/2004/08/events/event"">
    <System><Provider Name=""Microsoft-Windows-Kernel-Network""/><EventID>27</EventID><TimeCreated SystemTime=""2026-11-30T10:00:02.0000000Z""/></System>
    <EventData><Data Name=""PID"">1234</Data><Data Name=""size"">200</Data><Data Name=""daddr"">2001:4860:4860::8888</Data><Data Name=""saddr"">fe80::1</Data><Data Name=""dport"">443</Data><Data Name=""sport"">50002</Data></EventData>
  </Event>
  <Event xmlns=""http://schemas.microsoft.com/win/2004/08/events/event"">
    <System><Provider Name=""Microsoft-Windows-Kernel-Network""/><EventID>14</EventID><TimeCreated SystemTime=""2026-11-30T10:00:03.0000000Z""/></System>
    <EventData><Data Name=""PID"">1234</Data><Data Name=""size"">1000</Data><Data Name=""daddr"">8.8.8.8</Data><Data Name=""saddr"">192.168.1.10</Data><Data Name=""dport"">443</Data><Data Name=""sport"">50000</Data></EventData>
  </Event>
</Events>";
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

        private static string ReadStringArgument(string[] args, string name)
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

        private static int ReadIntArgument(string[] args, string name, int fallback)
        {
            string text = ReadStringArgument(args, name);
            int value;
            return !string.IsNullOrWhiteSpace(text) && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value)
                ? value
                : fallback;
        }

        private static IPAddress IncrementAddress(IPAddress address)
        {
            byte[] bytes = address.GetAddressBytes();
            for (int i = bytes.Length - 1; i >= 0; i--)
            {
                if (bytes[i] < 255)
                {
                    bytes[i]++;
                    break;
                }

                bytes[i] = 1;
            }

            return new IPAddress(bytes);
        }
    }
}






