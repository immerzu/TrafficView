using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;

namespace TrafficView
{
    internal static class SmokeTests
    {
        private static readonly string BaseDirectory = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly string PortableMarkerPath = Path.Combine(BaseDirectory, AppStorage.PortableMarkerFileName);
        private static readonly string ExportPath = Path.Combine(BaseDirectory, "usage-export.csv");

        public static int Main()
        {
            try
            {
                PreparePortableTestEnvironment();
                TestTrafficRateFormatter();
                TestTrafficRateSmoothing();
                TestTrafficUsageFormatter();
                TestRobustPeak();
                TestCalibrationInternetPolicy();
                TestPanelSkinCatalogPrefersDefaultFallback();
                TestSkinPathPolicyBlocksExternalPortableSkinPaths();
                TestPanelSkinCatalogIgnoresIncompleteSkins();
                TestMonitorSettingsNormalizesInvalidStoredValues();
                TestMonitorSettingsRecoversFromBackupWhenPrimaryIsInvalid();
                TestMonitorSettingsRoundTripPreservesSkinSelection();
                TestTrafficUsageLogRejectsEmptySamplesAndCountsPendingUsage();
                TestTrafficUsageLogHandlesLargeFilesAndInvalidRecords();
                TestTrafficUsageLogAppendsAfterPartialLine();
                TestTrafficUsageBackgroundFlushStaysResponsive();
                TestTrafficUsageBackgroundFlushHandlesConcurrentWriters();
                TestTrafficUsageSummariesStayConsistentDuringBackgroundFlush();
                TestTrafficUsageClearAllWaitsForBackgroundFlush();
                TestTrafficUsageShutdownFlushesPendingRecords();
                TestTrafficUsageShutdownKeepsPendingDataWhenFileIsLocked();
                TestTrafficUsageRescueFileIsImportedOnStartup();
                TestTrafficUsageRescueImportIsIdempotent();
                TestTrafficUsageRescueImportKeepsDataWhenTargetIsLocked();
                TestTrafficUsageRescueImportPreservesInvalidLines();
                TestTrafficUsageRescueImportKeepsIndependentIdenticalRecords();
                TestTrafficUsageRescueImportResumesAfterInterruptedAppend();
                TestTrafficUsageRescueImportBlocksRotation();
                TestTrafficUsageRescueMergeOnRepeatedShutdown();
                TestTrafficUsageShutdownKeepsOpenTransactionSeparate();
                TestTrafficUsageRescueDeleteFailureKeepsTransaction();
                TestTrafficUsageUnstoredUsageMessage();
                TestTrafficUsageMaintenanceSkipsFullScanForRecentFile();
                TestTrafficUsageMaintenanceScansLargeFileOnlyOnce();
                TestTrafficUsageMaintenanceRotatesRecordsOlderThanRetention();
                TestTrafficUsageMaintenanceRunsAfterRescueImportOfOldRecords();
                TestTrafficUsageSanitizesAdapterKeySeparator();
                TestTrafficUsageWeeklyStartIgnoresSystemRegion();
                TestTrafficUsageSummariesFlagBrokenCompressedArchive();
                TestTrafficUsageRotationMovesInvalidLinesToArchive();
                TestTrafficUsageClearAllReportsLockedFile();
                TestTrafficUsageDiagnosticsReportRescueState();
                TestMonitorSettingsSaveReportsFailureAndKeepsZeroTransparency();
                TestTrafficUsageFormatterCsvSafety();
                TestTrafficUsageExportTargetProtectionAndAtomicWrite();
                TestMonitorSettingsClampsStoredPopupLocation();
                TestDiagnosticsExportProtectsInternalFiles();
                TestStoragePathContainment();
                TestPathIdentityComparesAndContains();
                TestAtomicFileWritesAndReplaces();
                TestDialogsAreNotTopMostAndAccessible();
                TestTrafficBaselinePolicyHandlesSourceAndAdapterChanges();
                TestTrafficBaselinePolicyKeepsSameDisplayNameButDifferentId();
                TestSkinPngHeaderValidation();
                TestOverlayMouseUpPolicy();
                TestTrafficUsageShutdownUsesNewGenerationWhenRescueFileIsLocked();
                TestTrafficUsageShutdownReportsFailureWhenWorkerTimeoutIsExceeded();
                TestTrafficUsageFlushesSingleRecordImmediately();
                TestTrafficUsageRescueAppendsToUnfinishedGeneration();
                TestTrafficUsageCompressesArchiveWhileRescueTransactionIsOpen();
                TestTrafficUsageDiagnosticsReportsRescueBytes();
                TestTrafficUsageRescuesWhenUsagePathIsNotAFile();
                TestTrafficUsageRecoversFromTruncatedMultibyteTail();
                TestTrafficUsageExportDuringBackgroundFlush();
                TestTrafficUsageLogRoundTrip();
                TestTrafficUsageLogCsvInjectionPrevention();
                TestTrafficUsageLogExportBlocksCompressedArchiveTarget();
                TestAppLogRotatesLargeLogFile();
                TestDiagnosticsExportIncludesRotatedLogs();
                TestDiagnosticsExportSurvivesLockedLogFile();
                TestDiagnosticsExportManifest();
                TestStorageDiagnosticsReportsWritableSettingsPath();
                TestRuntimeDiagnosticsReportsMemoryAndStartup();
                TestUsageWindowClassifiedRows();
                TestClassifiedUsageMonthSnapshot();
                TestClassifiedUsageCalendarBoundaries();
                TestClassifiedUsageZeroAndMissingMeasurements();
                TestClassifiedUsageConcurrentFlushAndRestart();
                TestClassifiedUsageLockedWriteRecovery();
                TestClassifiedUsageLockedShutdownRescue();
                TestClassifiedUsageRotationAndArchives();
                TestClassifiedUsageInvalidRecordsAndPathProtection();
                TestUsagePeriodMath();
                TestDailyTotalsForCharts();
                Console.WriteLine("Smoke tests passed.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.Message);
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
        }

        private static void TestUsageWindowClassifiedRows()
        {
            TrafficUsageSummary daily = new TrafficUsageSummary();
            daily.DownloadBytes = 6000;
            daily.UploadBytes = 5000;
            TrafficUsageSummary weekly = new TrafficUsageSummary();
            weekly.DownloadBytes = 60000;
            weekly.UploadBytes = 50000;
            TrafficUsageSummary monthly = new TrafficUsageSummary();
            monthly.DownloadBytes = 600000;
            monthly.UploadBytes = 500000;

            ClassifiedUsageSummaries classified = new ClassifiedUsageSummaries();
            classified.HasData = true;
            classified.Daily.IntranetDownloadBytes = 1000;
            classified.Daily.IntranetUploadBytes = 2000;
            classified.Daily.InternetDownloadBytes = 3000;
            classified.Daily.InternetUploadBytes = 4000;
            classified.Weekly.IntranetDownloadBytes = 10000;
            classified.Weekly.IntranetUploadBytes = 20000;
            classified.Weekly.InternetDownloadBytes = 30000;
            classified.Weekly.InternetUploadBytes = 40000;
            classified.Monthly.IntranetDownloadBytes = 100000;
            classified.Monthly.IntranetUploadBytes = 200000;
            classified.Monthly.InternetDownloadBytes = 300000;
            classified.Monthly.InternetUploadBytes = 400000;

            UsageWindowData data = new UsageWindowData("Test", daily, monthly, weekly, false, classified);
            using (UsageSummaryForm form = new UsageSummaryForm(
                delegate { return data; },
                delegate { return true; },
                delegate(long bytes) { return TrafficUsageFormatter.FormatAmount(bytes); },
                delegate(string path) { return true; }))
            {
                MethodInfo apply = typeof(UsageSummaryForm).GetMethod(
                    "ApplyUsageData",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (apply == null)
                {
                    throw new InvalidOperationException("ApplyUsageData wurde nicht gefunden.");
                }

                apply.Invoke(form, new object[] { data });

                AssertLabel(form, "dailyInternetDownloadValueLabel", TrafficUsageFormatter.FormatAmount(3000));
                AssertLabel(form, "dailyInternetUploadValueLabel", TrafficUsageFormatter.FormatAmount(4000));
                AssertLabel(form, "dailyInternetTotalValueLabel", TrafficUsageFormatter.FormatAmount(7000));
                AssertTrue(typeof(UsageSummaryForm).GetField("dailyTotalValueLabel", BindingFlags.Instance | BindingFlags.NonPublic) == null,
                    "Adapter-Gesamtverbrauch darf nicht mehr angezeigt werden.");
                AssertTrue(typeof(UsageSummaryForm).GetField("dailyIntranetDownloadValueLabel", BindingFlags.Instance | BindingFlags.NonPublic) == null,
                    "Intranet darf nicht mehr als Verbrauchsstatistik angezeigt werden.");
                foreach (string fieldName in new[] { "uploadCard", "downloadCard", "totalCard" })
                {
                    FieldInfo cardField = typeof(UsageSummaryForm).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                    UsageSummaryCard card = cardField == null ? null : cardField.GetValue(form) as UsageSummaryCard;
                    long expected = fieldName == "uploadCard" ? 400000L : (fieldName == "downloadCard" ? 300000L : 700000L);
                    AssertTrue(card != null, "Monats-Summenfeld fehlt: " + fieldName);
                    AssertEqual(TrafficUsageFormatter.FormatAmount(expected), card.Value, "Monatsfelder muessen ausschliesslich Internetwerte enthalten.");
                }

                FieldInfo gridField = typeof(UsageSummaryForm).GetField("usageGrid", BindingFlags.Instance | BindingFlags.NonPublic);
                TableLayoutPanel grid = gridField == null ? null : gridField.GetValue(form) as TableLayoutPanel;
                if (grid == null || grid.RowCount != 4)
                {
                    throw new InvalidOperationException("Verbrauchstabelle hat nicht vier Zeilen.");
                }

                int rowSum = 0;
                for (int i = 0; i < grid.RowStyles.Count; i++)
                {
                    rowSum += (int)grid.RowStyles[i].Height;
                }

                int gridHeight = Math.Max(grid.Height, grid.MinimumSize.Height);
                if (gridHeight + 1 < rowSum)
                {
                    throw new InvalidOperationException("Verbrauchstabelle ist zu niedrig fuer alle Zeilen (Height " + grid.Height + ", Rows " + rowSum + ", Styles " + grid.RowStyles.Count + ").");
                }

                UsageWindowData withoutClassified = new UsageWindowData("Test", daily, monthly, weekly, false, null);
                apply.Invoke(form, new object[] { withoutClassified });
                AssertLabel(form, "dailyInternetUploadValueLabel", "\u2013");
                AssertLabel(form, "dailyInternetTotalValueLabel", "\u2013");
                AssertLabel(form, "monthlyInternetTotalValueLabel", "\u2013");

                string longStatus = "Internetmessung unterbrochen; automatische Wiederaufnahme ausstehend. " +
                    "Gespeicherte Messwerte bleiben sichtbar. Die Verbrauchsdatei konnte voruebergehend nicht gespeichert werden; " +
                    "die neu erfassten Werte befinden sich weiterhin im Arbeitsspeicher und werden erneut geschrieben.";
                apply.Invoke(form, new object[] { new UsageWindowData("Alle physischen Internetverbindungen", daily, monthly, weekly,
                    false, null, null, null, null, longStatus) });
                form.PerformLayout();
                FieldInfo headerLabelField = typeof(UsageSummaryForm).GetField("adapterValueLabel", BindingFlags.Instance | BindingFlags.NonPublic);
                Label headerLabel = (Label)headerLabelField.GetValue(form);
                Size requiredHeader = TextRenderer.MeasureText(headerLabel.Text, headerLabel.Font,
                    new Size(Math.Max(100, headerLabel.Width - 8), int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                AssertTrue(headerLabel.Height >= requiredHeader.Height,
                    "Langer Erfassungsstatus muss vollstaendig in den dynamischen Fensterkopf passen.");

                ClassifiedUsageSummaries zero = new ClassifiedUsageSummaries();
                zero.Daily.HasMeasurement = true;
                zero.Weekly.HasMeasurement = true;
                zero.Monthly.HasMeasurement = true;
                apply.Invoke(form, new object[] { new UsageWindowData("Test", daily, monthly, weekly, false, zero) });
                AssertLabel(form, "dailyInternetTotalValueLabel", "0 B");
                AssertLabel(form, "monthlyInternetTotalValueLabel", "0 B");

                UsageBarGroup tooltipGroup = new UsageBarGroup();
                tooltipGroup.StartDate = new DateTime(2026, 12, 1);
                tooltipGroup.EndDate = tooltipGroup.StartDate;
                tooltipGroup.HasClassifiedData = true;
                tooltipGroup.IntranetDownloadBytes = 99999999;
                tooltipGroup.InternetDownloadBytes = 1234;
                tooltipGroup.InternetUploadBytes = 4321;
                using (UsageBarChart chart = new UsageBarChart())
                {
                    MethodInfo tooltip = typeof(UsageBarChart).GetMethod("BuildTooltip", BindingFlags.Instance | BindingFlags.NonPublic);
                    string text = (string)tooltip.Invoke(chart, new object[] { tooltipGroup });
                    AssertTrue(text.Contains(1234L.ToString("N0") + " B") && text.Contains(4321L.ToString("N0") + " B") &&
                        text.Contains(5555L.ToString("N0") + " B"), "Tooltip muss exakte Internet-Bytes und deren Summe enthalten.");
                    AssertTrue(!text.Contains("Intranet"), "Tooltip darf keine Intranetstatistik enthalten.");
                }
            }
        }

        private static DateTime ClassifiedLocal(int year, int month, int day, int hour, int minute)
        {
            return new DateTime(year, month, day, hour, minute, 0, DateTimeKind.Local);
        }

        private static string ClassifiedLine(DateTime local, string adapter, long intranetDown, long intranetUp, long down, long up)
        {
            return local.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture) + "|" + adapter + "|" +
                intranetDown + "|" + intranetUp + "|" + down + "|" + up;
        }

        private static void CleanupClassifiedTestData()
        {
            string directory = BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            AssertEqual("smoke-tests", Path.GetFileName(directory), "Klassifizierte Testdaten duerfen nur im isolierten Smoke-Testordner liegen.");
            AssertTrue(AppStorage.IsPortableMode && string.Equals(Path.GetFullPath(AppStorage.GetSettingsDirectoryPath()),
                Path.GetFullPath(BaseDirectory), StringComparison.OrdinalIgnoreCase), "Tests duerfen keine produktiven Datenordner verwenden.");
            foreach (string path in Directory.GetFiles(BaseDirectory, "Verbrauch_Klassifiziert*", SearchOption.TopDirectoryOnly))
            {
                File.Delete(path);
            }
        }

        private static void AssertInternetSummary(ClassifiedUsageSummary summary, long down, long up, string message)
        {
            AssertEqual(down, summary.InternetDownloadBytes, message + " Download");
            AssertEqual(up, summary.InternetUploadBytes, message + " Upload");
        }

        private static void TestClassifiedUsageMonthSnapshot()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 1, 12, 0);
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                log.QueueUsageAt(ClassifiedLocal(2026, 11, 30, 23, 59).ToUniversalTime(), "LAN", 1, 2, 9000000, 8000000);
                log.QueueUsageAt(ClassifiedLocal(2026, 12, 1, 0, 0).ToUniversalTime(), "LAN", 70000, 80000, 10, 20);
                log.QueueUsageAt(now.AddMinutes(-1).ToUniversalTime(), "WLAN", 90000, 100000, 30, 40);
                log.QueueUsageAt(now.AddMinutes(1).ToUniversalTime(), "LAN", 0, 0, 5000000, 6000000);
                ClassifiedUsageSnapshot snapshot = log.GetMonthSnapshot(null, now);
                AssertInternetSummary(snapshot.Summaries.Daily, 40, 60, "Erster Monatstag heute");
                AssertInternetSummary(snapshot.Summaries.Weekly, 40, 60, "Erster Monatstag Woche darf Vormonat nicht enthalten");
                AssertInternetSummary(snapshot.Summaries.Monthly, 40, 60, "Erster Monatstag Monat");
                AssertEqual(now, snapshot.EvaluatedAtLocal, "Ein Auswertungszeitpunkt fuer alle Ansichten.");
                AssertEqual(1, snapshot.Days.Count, "Nur der bereits gemessene Tag darf in der Datenbasis stehen.");
                AssertEqual(40L, snapshot.Days[now.Date][2], "Diagramm-Download muss Tabellenwert entsprechen.");
                AssertEqual(60L, snapshot.Days[now.Date][3], "Diagramm-Upload muss Tabellenwert entsprechen.");
                AssertInternetSummary(log.GetMonthSnapshot("lan", now).Summaries.Monthly, 10, 20, "Adapterfilter ohne Beachtung Grossschreibung");
                AssertTrue(!snapshot.Summaries.IsIncomplete, "Gueltige Daten duerfen nicht als defekt gelten.");
            }
            using (ClassifiedUsageLog restarted = new ClassifiedUsageLog())
            {
                AssertInternetSummary(restarted.GetMonthSnapshot(null, now).Summaries.Monthly, 40, 60, "Neustart ohne Doppelbuchung");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageCalendarBoundaries()
        {
            CleanupClassifiedTestData();
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                DateTime jan = ClassifiedLocal(2027, 1, 1, 0, 15);
                log.QueueUsageAt(ClassifiedLocal(2026, 12, 31, 23, 59).ToUniversalTime(), "LAN", 0, 0, 10000, 20000);
                log.QueueUsageAt(ClassifiedLocal(2027, 1, 1, 0, 0).ToUniversalTime(), "LAN", 0, 0, 11, 22);
                AssertInternetSummary(log.GetMonthSnapshot(null, jan).Summaries.Monthly, 11, 22, "Jahreswechsel mit lokaler Mitternacht");
                log.QueueUsageAt(ClassifiedLocal(2024, 2, 1, 0, 0).ToUniversalTime(), "LAN", 0, 0, 1, 2);
                log.QueueUsageAt(ClassifiedLocal(2024, 2, 28, 23, 59).ToUniversalTime(), "LAN", 0, 0, 10, 20);
                log.QueueUsageAt(ClassifiedLocal(2024, 2, 29, 0, 0).ToUniversalTime(), "LAN", 0, 0, 100, 200);
                log.QueueUsageAt(ClassifiedLocal(2024, 3, 1, 0, 0).ToUniversalTime(), "LAN", 0, 0, 1000, 2000);
                ClassifiedUsageSnapshot leap = log.GetMonthSnapshot(null, ClassifiedLocal(2024, 2, 29, 12, 0));
                AssertInternetSummary(leap.Summaries.Daily, 100, 200, "Schalttag");
                AssertInternetSummary(leap.Summaries.Weekly, 110, 220, "Woche Montag bis Sonntag");
                AssertInternetSummary(leap.Summaries.Monthly, 111, 222, "Schaltmonat mit UTC-Speicherung und lokaler Auswertung");
                AssertEqual(3, leap.Days.Count, "Alle drei Februartage muessen enthalten bleiben.");
                AssertTrue(leap.Days.ContainsKey(ClassifiedLocal(2024, 2, 29, 0, 0).Date), "UTC-Datensatz muss dem lokalen Schalttag zugeordnet werden.");
                ClassifiedUsageSnapshot march = log.GetMonthSnapshot(null, ClassifiedLocal(2024, 3, 1, 0, 1));
                AssertInternetSummary(march.Summaries.Daily, 1000, 2000, "Monatswechsel waehrend laufendem Log");
                AssertInternetSummary(march.Summaries.Weekly, 1000, 2000, "Angebrochene Woche auf neuen Monat begrenzen");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageZeroAndMissingMeasurements()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 3, 12, 0);
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                AssertTrue(!log.GetMonthSnapshot(null, now).Summaries.Monthly.HasData, "Fehlende Erfassung darf nicht als gemessene Null gelten.");
                log.QueueUsageAt(now.AddMinutes(-1).ToUniversalTime(), "LAN", 0, 0, 0, 0);
                ClassifiedUsageSnapshot zero = log.GetMonthSnapshot(null, now);
                AssertTrue(zero.Summaries.Daily.HasData && zero.Summaries.Weekly.HasData && zero.Summaries.Monthly.HasData,
                    "Erfasster Nullverbrauch muss als Messung erhalten bleiben.");
                AssertInternetSummary(zero.Summaries.Monthly, 0, 0, "Gemessener Nullverbrauch");
                AssertEqual(1, zero.Days.Count, "Nullmessung muss auch den Diagrammen zur Verfuegung stehen.");
                ClassifiedUsageSnapshot nextDay = log.GetMonthSnapshot(null, now.AddDays(1));
                AssertTrue(!nextDay.Summaries.Daily.HasData && nextDay.Summaries.Monthly.HasData,
                    "Fehlender heutiger Wert darf gespeicherte Monatswerte nicht verbergen.");
            }
            using (ClassifiedUsageLog restarted = new ClassifiedUsageLog())
            {
                AssertTrue(restarted.GetMonthSnapshot(null, now).Summaries.Daily.HasData, "Nullmessung muss Neustart ueberstehen.");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageConcurrentFlushAndRestart()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 3, 12, 0);
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                List<Thread> workers = new List<Thread>();
                Exception workerFailure = null;
                object failureLock = new object();
                for (int worker = 0; worker < 4; worker++)
                {
                    Thread thread = new Thread(delegate()
                    {
                        try
                        {
                            for (int sample = 0; sample < 100; sample++)
                            {
                                log.QueueUsageAt(now.AddMinutes(-1).ToUniversalTime(), "LAN", 0, 0, 1, 2);
                                if ((sample % 25) == 0) log.Flush();
                            }
                        }
                        catch (Exception ex) { lock (failureLock) { workerFailure = ex; } }
                    });
                    workers.Add(thread);
                }
                foreach (Thread thread in workers) thread.Start();
                foreach (Thread thread in workers) AssertTrue(thread.Join(10000), "Paralleler Verbrauchstest darf nicht haengen.");
                AssertTrue(workerFailure == null, "Paralleles Queue/Flush darf keine Ausnahme ausloesen.");
                log.Flush();
                AssertInternetSummary(log.GetMonthSnapshot(null, now).Summaries.Monthly, 400, 800, "Jede parallele Messung genau einmal");
                AssertEqual(400, File.ReadAllLines(ClassifiedUsageLog.GetFilePath()).Length, "Keine fehlenden oder doppelten Buchungen.");
            }
            using (ClassifiedUsageLog restarted = new ClassifiedUsageLog())
            {
                AssertInternetSummary(restarted.GetMonthSnapshot(null, now).Summaries.Monthly, 400, 800, "Persistenz paralleler Messungen nach Neustart");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageLockedWriteRecovery()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 3, 12, 0);
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                log.QueueUsageAt(now.AddMinutes(-2).ToUniversalTime(), "LAN", 0, 0, 10, 20);
                log.Flush();
                using (FileStream held = new FileStream(ClassifiedUsageLog.GetFilePath(), FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    log.QueueUsageAt(now.AddMinutes(-1).ToUniversalTime(), "LAN", 0, 0, 30, 40);
                    log.Flush();
                    AssertTrue(log.HasWriteError, "Gesperrte Ersetzung muss als Schreibfehler erkannt werden.");
                    ClassifiedUsageSnapshot pending = log.GetMonthSnapshot(null, now);
                    AssertTrue(pending.Summaries.IsIncomplete, "Speicherstoerung muss sichtbar sein.");
                    AssertInternetSummary(pending.Summaries.Monthly, 40, 60, "Gespeicherte und noch ausstehende Messwerte sichtbar halten");
                }
                log.Flush();
                AssertTrue(!log.HasWriteError, "Nach Freigabe muss die Speicherung automatisch wieder funktionieren.");
                AssertEqual(2, File.ReadAllLines(ClassifiedUsageLog.GetFilePath()).Length, "Erholung darf keine Zeile doppelt buchen.");
            }
            using (ClassifiedUsageLog restarted = new ClassifiedUsageLog())
            {
                AssertInternetSummary(restarted.GetMonthSnapshot(null, now).Summaries.Monthly, 40, 60, "Schreibstoerung nach Neustart korrekt aufsummieren");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageLockedShutdownRescue()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 3, 12, 0);
            File.WriteAllText(ClassifiedUsageLog.GetFilePath(), ClassifiedLine(now.AddMinutes(-2), "LAN", 0, 0, 10, 20) + Environment.NewLine);
            using (FileStream held = new FileStream(ClassifiedUsageLog.GetFilePath(), FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                using (ClassifiedUsageLog log = new ClassifiedUsageLog())
                {
                    log.QueueUsageAt(now.AddMinutes(-1).ToUniversalTime(), "LAN", 0, 0, 30, 40);
                }
                AssertEqual(1, Directory.GetFiles(BaseDirectory, "Verbrauch_Klassifiziert.archiv.*.txt").Length,
                    "Nicht schreibbare aktive Datei erfordert separates unveraendertes Rettungssegment.");
            }
            using (ClassifiedUsageLog restarted = new ClassifiedUsageLog())
            {
                AssertInternetSummary(restarted.GetMonthSnapshot(null, now).Summaries.Monthly, 40, 60, "Rettungssegment nach Neustart einmal lesen");
                AssertInternetSummary(restarted.GetMonthSnapshot(null, now).Summaries.Monthly, 40, 60, "Wiederholtes Lesen darf Rettung nicht doppelt importieren");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageRotationAndArchives()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 3, 12, 0);
            string oldArchive = ClassifiedLine(now.AddDays(-1), "LAN", 3, 4, 100, 200);
            File.WriteAllText(ClassifiedUsageLog.GetArchiveFilePath(), oldArchive + Environment.NewLine);
            string line = ClassifiedLine(now.AddMinutes(-1), new string('A', 100), 0, 0, 1, 2);
            File.WriteAllLines(ClassifiedUsageLog.GetFilePath(), Enumerable.Repeat(line, 3000));
            AssertTrue(new FileInfo(ClassifiedUsageLog.GetFilePath()).Length > 256L * 1024L, "Rotationsfixture muss die echte Grenze ueberschreiten.");
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                log.QueueUsageAt(now.ToUniversalTime(), "WLAN", 0, 0, 7, 11);
                log.Flush();
                AssertEqual(1, Directory.GetFiles(BaseDirectory, "Verbrauch_Klassifiziert.archiv.*.txt").Length,
                    "Grosse aktive Datei muss in ein eigenes Segment umbenannt werden.");
                AssertEqual(oldArchive, File.ReadAllLines(ClassifiedUsageLog.GetArchiveFilePath())[0], "Historisches Altarchiv darf nicht veraendert werden.");
                AssertEqual(1, File.ReadAllLines(ClassifiedUsageLog.GetFilePath()).Length, "Neue aktive Datei enthaelt nur neue Messungen.");
                AssertInternetSummary(log.GetMonthSnapshot(null, now).Summaries.Monthly, 3107, 6211, "Altarchiv, Segment und neue Datei einheitlich lesen");
            }
            using (ClassifiedUsageLog restarted = new ClassifiedUsageLog())
            {
                AssertInternetSummary(restarted.GetMonthSnapshot(null, now).Summaries.Monthly, 3107, 6211, "Rotation muss Neustart ohne Datenverlust ueberstehen");
            }
            CleanupClassifiedTestData();
        }

        private static void TestClassifiedUsageInvalidRecordsAndPathProtection()
        {
            CleanupClassifiedTestData();
            DateTime now = ClassifiedLocal(2026, 12, 3, 12, 0);
            File.WriteAllLines(ClassifiedUsageLog.GetFilePath(), new[]
            {
                ClassifiedLine(now.AddMinutes(-1), "LAN", 0, 0, 10, 20),
                "unvollstaendig",
                ClassifiedLine(now.AddMinutes(-1), "LAN", 0, 0, -50, 20),
                "2026-12-03T11:00:00|LAN|0|0|999|999"
            });
            using (ClassifiedUsageLog log = new ClassifiedUsageLog())
            {
                ClassifiedUsageSnapshot snapshot = log.GetMonthSnapshot(null, now);
                AssertTrue(snapshot.Summaries.IsIncomplete, "Defekte oder zeitzonenlose Datensaetze muessen als unvollstaendig erkennbar sein.");
                AssertInternetSummary(snapshot.Summaries.Monthly, 10, 20, "Defekte Werte nicht schaetzen oder uebernehmen");
            }
            AssertTrue(ClassifiedUsageLog.IsInternalPath(ClassifiedUsageLog.GetFilePath()), "Export muss aktive Internetdaten schuetzen.");
            AssertTrue(ClassifiedUsageLog.IsInternalPath(ClassifiedUsageLog.GetArchiveFilePath()), "Export muss historische Internetdaten schuetzen.");
            AssertTrue(ClassifiedUsageLog.IsInternalPath(Path.Combine(BaseDirectory, "Verbrauch_Klassifiziert.archiv.test.txt")), "Export muss neue Archivsegmente schuetzen.");
            AssertTrue(!ClassifiedUsageLog.IsInternalPath(ExportPath), "Normaler CSV-Export muss erlaubt bleiben.");
            AssertTrue(!ClassifiedUsageLog.IsInternalPath(Path.Combine(BaseDirectory, "export", ClassifiedUsageLog.FileName)),
                "Dateinamen in einem anderen Ordner duerfen nicht als interne Verbrauchsdatei gelten.");
            CleanupClassifiedTestData();
        }

        private static void TestUsagePeriodMath()
        {
            AssertEqual(29, UsagePeriodMath.GetMonthEnd(new DateTime(2024, 2, 10)).Day, "Februar 2024 muss 29 Tage haben.");
            AssertEqual(28, UsagePeriodMath.GetMonthEnd(new DateTime(2025, 2, 10)).Day, "Februar 2025 muss 28 Tage haben.");
            AssertEqual(31, UsagePeriodMath.GetMonthEnd(new DateTime(2026, 12, 10)).Day, "Dezember muss 31 Tage haben.");
            AssertEqual(new DateTime(2027, 1, 1), UsagePeriodMath.GetMonthStart(new DateTime(2027, 1, 15)), "Monatsstart Januar 2027.");

            List<UsageDateRange> february = UsagePeriodMath.GetWeekRanges(
                new DateTime(2024, 2, 1),
                new DateTime(2024, 2, 29));
            AssertTrue(february.Count >= 5, "Februar 2024 muss mindestens fuenf Wochenbereiche haben.");
            AssertEqual(new DateTime(2024, 2, 1), february[0].Start, "Erste Woche muss am Monatsersten beginnen.");
            AssertEqual(new DateTime(2024, 2, 4), february[0].End, "Erste Woche muss am Sonntag enden.");
            AssertEqual(new DateTime(2024, 2, 29), february[february.Count - 1].End, "Letzte Woche muss am Monatsende enden.");
            for (int i = 1; i < february.Count; i++)
            {
                AssertEqual(february[i - 1].End.AddDays(1), february[i].Start, "Wochenbereiche muessen lueckenlos sein.");
                AssertTrue(february[i].Start.DayOfWeek == DayOfWeek.Monday || february[i].Start.Day == 1, "Wochenstart muss Montag oder Monatserster sein.");
                AssertTrue(february[i].End.DayOfWeek == DayOfWeek.Sunday || february[i].End.Day == 29, "Wochenende muss Sonntag oder Monatsletzter sein.");
            }

            List<UsageDateRange> december = UsagePeriodMath.GetWeekRanges(
                new DateTime(2026, 12, 1),
                new DateTime(2026, 12, 31));
            AssertEqual(new DateTime(2026, 12, 31), december[december.Count - 1].End, "Dezember 2026 muss am 31. enden.");
            AssertTrue(december[0].Start == new DateTime(2026, 12, 1) || december[0].Start.DayOfWeek == DayOfWeek.Monday, "Dezemberstart korrekt beschneiden.");
        }
        private static void TestDailyTotalsForCharts()
        {
            DateTime now = DateTime.Now;
            DateTime monthStart = new DateTime(now.Year, now.Month, 1);
            DateTime dayOne = monthStart.AddHours(12);
            DateTime dayTwo = monthStart.AddDays(1).AddHours(12);
            DateTime previousMonth = monthStart.AddDays(-3).AddHours(12);
            string adapterKey = "charts-test-" + Guid.NewGuid().ToString("N");

            string trafficPath = TrafficUsageLog.GetUsageFilePath();
            File.AppendAllText(
                trafficPath,
                previousMonth.ToUniversalTime().ToString("o") + "|" + adapterKey + "|999|999" + Environment.NewLine +
                dayOne.ToUniversalTime().ToString("o") + "|" + adapterKey + "|100|10" + Environment.NewLine +
                dayTwo.ToUniversalTime().ToString("o") + "|" + adapterKey + "|200|20" + Environment.NewLine);

            string classifiedPath = ClassifiedUsageLog.GetFilePath();
            File.AppendAllText(
                classifiedPath,
                previousMonth.ToUniversalTime().ToString("o") + "|" + adapterKey + "|9|9|9|9" + Environment.NewLine +
                dayOne.ToUniversalTime().ToString("o") + "|" + adapterKey + "|1|2|3|4" + Environment.NewLine +
                dayTwo.ToUniversalTime().ToString("o") + "|" + adapterKey + "|5|6|7|8" + Environment.NewLine);

            TrafficUsageLog log = new TrafficUsageLog();
            ClassifiedUsageLog classified = new ClassifiedUsageLog();
            try
            {
                Dictionary<DateTime, long[]> totals = log.GetDailyTotals(adapterKey, monthStart);
                AssertTrue(totals.ContainsKey(dayOne.Date), "Tageswert Tag 1 fehlt.");
                AssertEqual(2, totals.Count, "Nur Tage des aktuellen Monats duerfen enthalten sein.");
                AssertEqual(100L, totals[dayOne.Date][0], "Download Tag 1.");
                AssertEqual(10L, totals[dayOne.Date][1], "Upload Tag 1.");
                AssertEqual(200L, totals[dayTwo.Date][0], "Download Tag 2.");

                Dictionary<DateTime, long[]> classifiedTotals = classified.GetDailyTotals(adapterKey, monthStart);
                AssertEqual(2, classifiedTotals.Count, "Nur klassifizierte Tage des aktuellen Monats.");
                AssertEqual(1L, classifiedTotals[dayOne.Date][0], "Intranet-Download Tag 1.");
                AssertEqual(4L, classifiedTotals[dayOne.Date][3], "Internet-Upload Tag 1.");
                AssertEqual(5L, classifiedTotals[dayTwo.Date][0], "Intranet-Download Tag 2.");
            }
            finally
            {
                classified.Dispose();
                log.Shutdown(TimeSpan.FromSeconds(2));
            }
        }
        private static void AssertLabel(UsageSummaryForm form, string fieldName, string expected)
        {
            FieldInfo field = typeof(UsageSummaryForm).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Label label = field == null ? null : field.GetValue(form) as Label;
            if (label == null)
            {
                throw new InvalidOperationException("Label nicht gefunden: " + fieldName);
            }

            if (!string.Equals(label.Text, expected, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Label " + fieldName + " erwartet '" + expected + "', gefunden '" + label.Text + "'.");
            }
        }
        private static void PreparePortableTestEnvironment()
        {
            Directory.CreateDirectory(BaseDirectory);
            File.WriteAllText(PortableMarkerPath, string.Empty);
            CleanupFile(MonitorSettingsTestPaths.SettingsPath);
            CleanupFile(MonitorSettingsTestPaths.SettingsBackupPath);
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();
            CleanupFile(ExportPath);
            CleanupDirectory(Path.Combine(BaseDirectory, "Skins"));
            CleanupDirectory(Path.Combine(BaseDirectory, "TrafficView"));
            PanelSkinCatalog.Reload();
        }

        private static void TestTrafficRateFormatter()
        {
            AssertEqual("0 B/s", TrafficRateFormatter.FormatSpeed(-1D), "Negative speeds should be clamped to zero.");
            AssertEqual("512 B/s", TrafficRateFormatter.FormatSpeed(512D), "Byte speeds should stay in bytes.");
            AssertEqual(string.Format("{0:0.0} KB/s", 1D), TrafficRateFormatter.FormatSpeed(1024D), "One kibibyte should use the KB/s unit.");
            AssertEqual("10 KB/s", TrafficRateFormatter.FormatSpeed(10D * 1024D), "Two-digit KB/s speeds should avoid unnecessary trailing decimals.");
            AssertEqual("100 KB/s", TrafficRateFormatter.FormatSpeed(100D * 1024D), "Three-digit KB/s speeds should be rounded without decimals.");
            AssertEqual(string.Format("{0:0.0} MB/s", 1D), TrafficRateFormatter.FormatSpeed(1024D * 1024D), "One mebibyte should use the MB/s unit.");
        }

        private static void TestTrafficRateSmoothing()
        {
            Queue<double> samples = new Queue<double>();
            double[] weights = new double[] { 0.15D, 0.30D, 0.55D };

            AssertEqual(0D, TrafficRateSmoothing.GetSmoothedRate(samples, weights), "Empty sample sets should smooth to zero.");

            TrafficRateSmoothing.AddSample(samples, -100D, 3);
            AssertEqual(0D, TrafficRateSmoothing.GetSmoothedRate(samples, weights), "Negative samples should be clamped to zero.");

            samples = new Queue<double>();
            TrafficRateSmoothing.AddSample(samples, 100D, 3);
            TrafficRateSmoothing.AddSample(samples, 200D, 3);
            AssertEqual(164.705882D, Math.Round(TrafficRateSmoothing.GetSmoothedRate(samples, weights), 6), "Recent samples should use the tail of the weight table.");

            TrafficRateSmoothing.AddSample(samples, 400D, 3);
            AssertEqual(3, samples.Count, "Smoothing should keep only the configured sample count.");
            AssertEqual(295D, Math.Round(TrafficRateSmoothing.GetSmoothedRate(samples, weights), 6), "Three samples should use all smoothing weights.");
        }

        private static void TestTrafficUsageFormatter()
        {
            DateTime timestamp = new DateTime(2026, 4, 23, 15, 45, 30);
            // MathHelpers.GetStartOfWeek ist bewusst kulturunabhaengig (DUP-015):
            // Wochen beginnen immer am Montag, auch auf en-US-Systemen.
            DateTime expectedWeekStart = timestamp.Date.AddDays(-(((int)timestamp.DayOfWeek + 6) % 7));

            AssertEqual("0 B", TrafficUsageFormatter.FormatAmount(-1L), "Negative usage amounts should be clamped to zero.");
            AssertEqual("512 B", TrafficUsageFormatter.FormatAmount(512L), "Byte usage amounts should stay in bytes.");
            AssertEqual(string.Format("{0:0.0} KB", 1D), TrafficUsageFormatter.FormatAmount(1024L), "One kibibyte should use the KB unit.");
            AssertEqual("100 MB", TrafficUsageFormatter.FormatAmount(100L * 1024L * 1024L), "Large megabyte amounts should be rounded without decimals.");
            AssertEqual("23.04.2026 00:00:00", TrafficUsageFormatter.FormatPeriodStart(timestamp, TrafficUsagePeriod.Daily), "Daily period should start at midnight.");
            AssertEqual(expectedWeekStart.ToString("dd.MM.yyyy HH:mm:ss"), TrafficUsageFormatter.FormatPeriodStart(timestamp, TrafficUsagePeriod.Weekly), "Weekly period should always start on Monday, independent of the culture.");
            AssertEqual("01.04.2026 00:00:00", TrafficUsageFormatter.FormatPeriodStart(timestamp, TrafficUsagePeriod.Monthly), "Monthly period should start on the first day of the month.");
            AssertEqual("23.04.2026 15:45:30", TrafficUsageFormatter.FormatPeriodEnd(timestamp), "Period end should use the export timestamp.");
            AssertEqual("plain", TrafficUsageFormatter.EscapeCsvValue("plain"), "Plain CSV values should not be quoted.");
            AssertEqual("\"a;b\"\"c\"", TrafficUsageFormatter.EscapeCsvValue("a;b\"c"), "CSV values with separators or quotes should be quoted and escaped.");
        }

        private static void TestRobustPeak()
        {
            // 29 normale Werte, ein einzelner Burst: das 95-%-Perzentil ignoriert ihn.
            List<double> samples = new List<double>();
            for (int i = 0; i < 29; i++) samples.Add(10D);
            samples.Add(1000D);
            AssertEqual(10D, MathHelpers.RobustPeak(samples, 0.95D), "Robust peak should ignore a single burst.");
            AssertEqual(0D, MathHelpers.RobustPeak(new List<double>(), 0.95D), "Empty samples should yield zero.");
            AssertEqual(10D, MathHelpers.RobustPeak(new List<double>(new double[] { 10D }), 0.95D), "A single sample should be its own peak.");
            List<double> sustained = new List<double>();
            for (int i = 0; i < 30; i++) sustained.Add(20D + i);
            AssertEqual(47D, MathHelpers.RobustPeak(sustained, 0.95D), "Robust peak should track sustained high rates.");
        }

        private static void TestCalibrationInternetPolicy()
        {
            DateTime now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
            AssertEqual(false, CalibrationInternetPolicy.IsUsable(false, now.AddSeconds(-1D), now), "A snapshot without a physical adapter is not usable.");
            AssertEqual(true, CalibrationInternetPolicy.IsUsable(true, now.AddSeconds(-1D), now), "A fresh snapshot with a physical adapter is usable.");
            AssertEqual(false, CalibrationInternetPolicy.IsUsable(true, now.AddSeconds(-4D), now), "A stale snapshot is not usable.");
            AssertEqual(false, CalibrationInternetPolicy.IsUsable(true, DateTime.MinValue, now), "A snapshot without a timestamp is not usable.");

            double download;
            double upload;
            AssertEqual(true, CalibrationInternetPolicy.TryComputeRates(1048576L, 2048L, 1D, out download, out upload), "A one-second interval yields rates.");
            AssertEqual(1048576D, download, "Download rate is delta divided by elapsed seconds.");
            AssertEqual(2048D, upload, "Upload rate is delta divided by elapsed seconds.");
            AssertEqual(false, CalibrationInternetPolicy.TryComputeRates(1L, 0L, 0D, out download, out upload), "A zero interval is invalid.");
            AssertEqual(false, CalibrationInternetPolicy.TryComputeRates(1L, 0L, 6D, out download, out upload), "A gap above five seconds is invalid.");
            AssertEqual(false, CalibrationInternetPolicy.TryComputeRates(-1L, 0L, 1D, out download, out upload), "Negative deltas are invalid.");
        }

        private static void TestMonitorSettingsRoundTripPreservesSkinSelection()        {
            CreateTestSkin("09", "ModernGreen");
            PanelSkinCatalog.Reload();

            MonitorSettings settings = new MonitorSettings(
                "adapter-1",
                "Ethernet",
                1200D,
                1300D,
                1400D,
                true,
                true,
                35,
                "en",
                true,
                12,
                34,
                125,
                "09",
                PopupDisplayMode.SimpleBlue,
                PopupSectionMode.LeftOnly,
                false,
                true,
                true,
                PopupSectionMode.RightOnly);

            AssertEqual("09", settings.PanelSkinId, "PanelSkinId should preserve the selected valid skin.");
            settings.Save();

            MonitorSettings loaded = MonitorSettings.Load();
            AssertEqual("adapter-1", loaded.AdapterId, "AdapterId should round-trip.");
            AssertEqual("Ethernet", loaded.AdapterName, "AdapterName should round-trip.");
            AssertEqual("en", loaded.LanguageCode, "Language should round-trip.");
            AssertEqual(125, loaded.PopupScalePercent, "Popup scale should round-trip.");
            AssertEqual(12, loaded.PopupLocationX, "PopupLocationX should round-trip.");
            AssertEqual(34, loaded.PopupLocationY, "PopupLocationY should round-trip.");
            AssertEqual(PopupDisplayMode.SimpleBlue, loaded.PopupDisplayMode, "Display mode should round-trip.");
            AssertEqual(PopupSectionMode.LeftOnly, loaded.PopupSectionMode, "Popup section mode should round-trip.");
            AssertEqual(PopupSectionMode.RightOnly, loaded.TaskbarPopupSectionMode, "Taskbar popup section mode should round-trip.");
            AssertEqual("09", loaded.PanelSkinId, "Saved PanelSkinId should not be forced back to the default skin.");
        }

        private static void TestMonitorSettingsNormalizesInvalidStoredValues()
        {
            CreateTestSkin(PanelSkinCatalog.DefaultSkinId, "DefaultSkin");
            PanelSkinCatalog.Reload();

            File.WriteAllLines(
                MonitorSettingsTestPaths.SettingsPath,
                new[]
                {
                    "AdapterId=adapter-invalid",
                    "AdapterName=Invalid Adapter",
                    "CalibrationPeakBytesPerSecond=-50",
                    "CalibrationDownloadPeakBytesPerSecond=NaN",
                    "CalibrationUploadPeakBytesPerSecond=Infinity",
                    "TransparencyPercent=150",
                    "LanguageCode=missing-language",
                    "PopupScalePercent=123",
                    "PanelSkinId=missing-skin",
                    "PopupDisplayMode=unknown-mode",
                    "PopupSectionMode=LeftOnly",
                    "TaskbarPopupSectionMode=unknown-section"
                });

            MonitorSettings loaded = MonitorSettings.Load();
            AssertEqual("adapter-invalid", loaded.AdapterId, "Recognized settings should load the adapter id.");
            AssertEqual(0D, loaded.CalibrationPeakBytesPerSecond, "Negative calibration peaks should normalize to zero.");
            AssertEqual(0D, loaded.CalibrationDownloadPeakBytesPerSecond, "NaN download peaks should normalize to zero.");
            AssertEqual(0D, loaded.CalibrationUploadPeakBytesPerSecond, "Infinite upload peaks should normalize to zero.");
            AssertEqual(100, loaded.TransparencyPercent, "Transparency should be clamped to the supported range.");
            AssertEqual("de", loaded.LanguageCode, "Unknown language codes should fall back to German.");
            AssertEqual(125, loaded.PopupScalePercent, "Unsupported popup scales should normalize to the nearest supported value.");
            AssertEqual(PanelSkinCatalog.DefaultSkinId, loaded.PanelSkinId, "Unknown skins should fall back to the default skin.");
            AssertEqual(PopupDisplayMode.Standard, loaded.PopupDisplayMode, "Unknown display modes should fall back to Standard.");
            AssertEqual(PopupSectionMode.LeftOnly, loaded.PopupSectionMode, "Valid section modes should still be honored.");
            AssertEqual(PopupSectionMode.RightOnly, loaded.TaskbarPopupSectionMode, "Unknown taskbar section modes should fall back to the taskbar default.");
        }

        private static void TestMonitorSettingsRecoversFromBackupWhenPrimaryIsInvalid()
        {
            CreateTestSkin(PanelSkinCatalog.DefaultSkinId, "DefaultSkin");
            PanelSkinCatalog.Reload();

            File.WriteAllLines(
                MonitorSettingsTestPaths.SettingsPath,
                new[]
                {
                    "this is not a settings file",
                    "still invalid"
                });

            File.WriteAllLines(
                MonitorSettingsTestPaths.SettingsBackupPath,
                new[]
                {
                    "AdapterId=adapter-backup",
                    "AdapterName=Recovered Adapter",
                    "CalibrationPeakBytesPerSecond=4096",
                    "LanguageCode=en",
                    "PanelSkinId=" + PanelSkinCatalog.DefaultSkinId
                });

            MonitorSettings loaded = MonitorSettings.Load();
            AssertEqual("adapter-backup", loaded.AdapterId, "Backup settings should be used when the primary settings file is invalid.");
            AssertEqual("Recovered Adapter", loaded.AdapterName, "Backup settings should preserve adapter details.");
            AssertEqual("en", loaded.LanguageCode, "Backup settings should preserve language.");

            string restoredPrimaryText = File.ReadAllText(MonitorSettingsTestPaths.SettingsPath);
            AssertTrue(
                restoredPrimaryText.IndexOf("AdapterId=adapter-backup", StringComparison.OrdinalIgnoreCase) >= 0,
                "Recovered backup settings should be written back to the primary settings file.");
        }

        private static void TestPanelSkinCatalogPrefersDefaultFallback()
        {
            CreateTestSkin("07", "OlderSkin");
            CreateTestSkin(PanelSkinCatalog.DefaultSkinId, "DefaultSkin");
            PanelSkinCatalog.Reload();

            AssertEqual(
                PanelSkinCatalog.DefaultSkinId,
                PanelSkinCatalog.NormalizeSkinId(string.Empty),
                "Empty skin selections should fall back to the default skin when it exists.");
            AssertEqual(
                PanelSkinCatalog.DefaultSkinId,
                PanelSkinCatalog.NormalizeSkinId("missing"),
                "Unknown skin selections should fall back to the default skin when it exists.");

            PanelSkinDefinition fallbackSkin = PanelSkinCatalog.GetSkinById("missing");
            AssertTrue(fallbackSkin != null, "Missing skin lookup should return a fallback skin.");
            AssertEqual(
                PanelSkinCatalog.DefaultSkinId,
                fallbackSkin.Id,
                "Missing skin lookup should return the default skin when it exists.");
        }

        private static void TestSkinPathPolicyBlocksExternalPortableSkinPaths()
        {
            string outsideDirectoryPath = Path.Combine(Path.GetTempPath(), "TrafficViewExternalSkinSmokeTest");
            string errorMessage;

            AssertTrue(
                !PanelSkinCatalog.TryValidateSkinDirectory(outsideDirectoryPath, out errorMessage),
                "Portable skin validation should reject paths outside the app directory.");
            AssertTrue(
                errorMessage.IndexOf("ausserhalb des Portable-Verzeichnisses", StringComparison.OrdinalIgnoreCase) >= 0,
                "External portable skin paths should produce a clear path boundary error.");
        }

        private static void TestPanelSkinCatalogIgnoresIncompleteSkins()
        {
            CreateTestSkin(PanelSkinCatalog.DefaultSkinId, "DefaultSkin");
            string brokenSkinDirectoryPath = Path.Combine(BaseDirectory, "Skins", "BrokenSkin");
            Directory.CreateDirectory(brokenSkinDirectoryPath);
            File.WriteAllLines(
                Path.Combine(brokenSkinDirectoryPath, "skin.ini"),
                new[]
                {
                    "Id=99",
                    "DisplayNameFallback=BrokenSkin",
                    "SurfaceEffect=none"
                });

            string validationError;
            AssertTrue(
                !PanelSkinCatalog.TryValidateSkinDirectory(brokenSkinDirectoryPath, out validationError),
                "Incomplete skin directories should fail validation.");
            AssertTrue(
                validationError.IndexOf("fehlt", StringComparison.OrdinalIgnoreCase) >= 0,
                "Incomplete skin validation should describe missing files.");

            PanelSkinCatalog.Reload();
            AssertEqual(
                PanelSkinCatalog.DefaultSkinId,
                PanelSkinCatalog.NormalizeSkinId("99"),
                "Incomplete skins should be ignored and the default skin should remain available.");
        }

        private static void TestTrafficUsageLogRoundTrip()
        {
            MonitorSettings settings = new MonitorSettings(
                "adapter-usage",
                "Fiber",
                900D,
                panelSkinId: "09");

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(log.QueueUsage(settings, 1024L, 2048L), "First usage sample should be queued.");
            AssertTrue(log.QueueUsage(settings, 512L, 256L), "Second usage sample should be queued.");
            AssertTrue(log.FlushPending(), "Queued usage samples should flush successfully.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(1536L, summaries.Daily.DownloadBytes, "Daily download sum should match flushed samples.");
            AssertEqual(2304L, summaries.Daily.UploadBytes, "Daily upload sum should match flushed samples.");
            AssertEqual(3840L, summaries.Daily.TotalBytes, "Daily total should match flushed samples.");
            AssertEqual(1536L, summaries.Weekly.DownloadBytes, "Weekly download sum should match flushed samples.");
            AssertEqual(2304L, summaries.Monthly.UploadBytes, "Monthly upload sum should match flushed samples.");

            AssertTrue(log.ExportCsv(settings, "Fiber", ExportPath), "CSV export should succeed.");
            string[] csvLines = File.ReadAllLines(ExportPath);
            AssertEqual("TimestampUtc;AdapterId;AdapterName;DownloadBytes;UploadBytes", csvLines[0], "CSV header should match the export format.");
            AssertEqual(3, csvLines.Length, "CSV export should contain one header row and two data rows.");
            AssertTrue(csvLines.Skip(1).All(line => line.Contains(";adapter-usage;Fiber;")), "CSV rows should reference the selected adapter.");

            string compressedArchivePath = Path.Combine(BaseDirectory, "Verbrauch.archiv.2026-04.txt.gz");
            File.WriteAllText(compressedArchivePath, "compressed-archive-placeholder");

            AssertTrue(log.ClearAll(), "Usage data should be clearable.");
            TrafficUsageSummaries clearedSummaries = log.GetSummaries(settings);
            AssertEqual(0L, clearedSummaries.Daily.TotalBytes, "Daily total should be zero after clearing.");
            AssertTrue(!File.Exists(TrafficUsageLog.GetUsageFilePath()), "Active usage file should be gone after clearing.");
            AssertTrue(!File.Exists(TrafficUsageLog.GetUsageArchiveFilePath()), "Archive usage file should be gone after clearing.");
            AssertTrue(!File.Exists(compressedArchivePath), "Compressed usage archives should be gone after clearing.");
        }

        private static void TestTrafficUsageLogCsvInjectionPrevention()
        {
            MonitorSettings settings = new MonitorSettings(
                "adapter-csv",
                "NormalAdapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(log.QueueUsage(settings, 100L, 200L), "Usage sample should be queued for CSV injection test.");
            AssertTrue(log.FlushPending(), "Usage sample should be flushed for CSV injection test.");

            string[] injectionNames = new[] { "=cmd|calc", "+formula", "-value", "@import" };
            for (int i = 0; i < injectionNames.Length; i++)
            {
                string injectionName = injectionNames[i];
                string csvPath = Path.Combine(BaseDirectory, string.Format("usage-injection-{0}.csv", i));
                AssertTrue(log.ExportCsv(settings, injectionName, csvPath), "CSV export should succeed for injection name: " + injectionName);
                string[] csvLines = File.ReadAllLines(csvPath);
                AssertTrue(csvLines.Length >= 2, "CSV export should contain header and at least one data row.");
                string dataLine = csvLines[1];
                AssertTrue(
                    dataLine.Contains(";'" + injectionName + ";"),
                    "CSV injection value '" + injectionName + "' should be prefixed with single quote. Got: " + dataLine);
            }

            AssertTrue(log.ClearAll(), "Usage data should be clearable after CSV injection test.");
        }

        private static void TestTrafficUsageLogExportBlocksCompressedArchiveTarget()
        {
            MonitorSettings settings = new MonitorSettings(
                "adapter-gz-block",
                "GzBlockAdapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string compressedArchivePath = Path.Combine(BaseDirectory, "Verbrauch.archiv.2099-01.txt.gz");
            CleanupFile(compressedArchivePath);
            try
            {
                using (FileStream fileStream = new FileStream(compressedArchivePath, FileMode.CreateNew))
                using (GZipStream gzipStream = new GZipStream(fileStream, CompressionMode.Compress))
                using (StreamWriter writer = new StreamWriter(gzipStream))
                {
                    writer.Write("dummy");
                }

                TrafficUsageLog log = new TrafficUsageLog();
                AssertTrue(
                    !log.ExportCsv(settings, "GzBlockAdapter", compressedArchivePath),
                    "CSV export to a compressed usage archive path should be blocked.");
            }
            finally
            {
                CleanupFile(compressedArchivePath);
            }
        }

        private static void TestTrafficUsageLogRejectsEmptySamplesAndCountsPendingUsage()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-pending",
                "Pending Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(!log.QueueUsage(null, 1L, 1L), "Null settings should not queue usage.");
            AssertTrue(!log.QueueUsage(settings, 0L, 0L), "Empty usage samples should not be queued.");
            AssertTrue(!log.QueueUsage(settings, -1L, -2L), "Fully negative samples should not be queued.");
            AssertEqual(0, log.PendingRecordCount, "Rejected usage samples should not remain pending.");

            AssertTrue(log.QueueUsage(settings, -10L, 20L), "Partially valid samples should be queued after clamping.");
            AssertEqual(1, log.PendingRecordCount, "The valid clamped usage sample should be pending.");

            TrafficUsageSummaries pendingSummaries = log.GetSummaries(settings);
            AssertEqual(0L, pendingSummaries.Daily.DownloadBytes, "Negative pending download bytes should be clamped to zero.");
            AssertEqual(20L, pendingSummaries.Daily.UploadBytes, "Pending upload bytes should be included in daily summaries.");
            AssertEqual(20L, pendingSummaries.Daily.TotalBytes, "Pending totals should include clamped values.");

            AssertTrue(log.FlushPending(), "Pending usage should flush successfully.");
            AssertEqual(0, log.PendingRecordCount, "Flushed usage samples should be removed from the pending queue.");

            File.AppendAllLines(
                TrafficUsageLog.GetUsageFilePath(),
                new[]
                {
                    "not-a-valid-record",
                    string.Format(
                        System.Globalization.CultureInfo.InvariantCulture,
                        "{0}|other-adapter|900|900",
                        DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture))
                });

            TrafficUsageSummaries flushedSummaries = log.GetSummaries(settings);
            AssertEqual(0L, flushedSummaries.Daily.DownloadBytes, "Invalid and other-adapter records should not affect download totals.");
            AssertEqual(20L, flushedSummaries.Daily.UploadBytes, "Invalid and other-adapter records should not affect upload totals.");

            AssertTrue(log.ClearAll(), "Usage data should be clearable after invalid records are ignored.");
        }

        private static void TestTrafficUsageLogHandlesLargeFilesAndInvalidRecords()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-large",
                "Large Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            List<string> lines = new List<string>();
            string timestamp = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            for (int i = 0; i < 5000; i++)
            {
                lines.Add(string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "{0}|adapter-large|1|2",
                    timestamp));
            }

            lines.Add(string.Empty);
            lines.Add("invalid|adapter-large|x|y");
            lines.Add(string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}|other-adapter|100|100",
                timestamp));
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), lines.ToArray());

            TrafficUsageLog log = new TrafficUsageLog();
            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(5000L, summaries.Daily.DownloadBytes, "Large usage files should preserve valid download totals.");
            AssertEqual(10000L, summaries.Daily.UploadBytes, "Large usage files should preserve valid upload totals.");

            AssertTrue(log.QueueUsage(settings, 3L, 4L), "A new sample should still be queued after reading a large usage file.");
            AssertTrue(log.FlushPending(), "Atomic usage flush should succeed after reading a large usage file.");

            TrafficUsageSummaries updatedSummaries = log.GetSummaries(settings);
            AssertEqual(5003L, updatedSummaries.Daily.DownloadBytes, "Atomic append should keep existing valid records.");
            AssertEqual(10004L, updatedSummaries.Daily.UploadBytes, "Atomic append should add new records exactly once.");

            AssertTrue(log.ClearAll(), "Large usage data should be clearable.");
        }

        private static void TestTrafficUsageLogAppendsAfterPartialLine()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-partial",
                "Partial Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            File.WriteAllText(TrafficUsageLog.GetUsageFilePath(), "crash-partial-line-without-newline");

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(log.QueueUsage(settings, 7L, 8L), "A sample after a partial usage line should be queued.");
            AssertTrue(log.FlushPending(), "A sample after a partial usage line should flush successfully.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(7L, summaries.Daily.DownloadBytes, "Appended usage should not be glued to a partial invalid line.");
            AssertEqual(8L, summaries.Daily.UploadBytes, "Appended usage should remain parseable after a partial invalid line.");

            AssertTrue(log.ClearAll(), "Usage data with a partial line should be clearable.");
        }

        private static void TestTrafficUsageBackgroundFlushStaysResponsive()
        {
            const int lockDurationSeconds = 30;
            const int sampleIntervalMilliseconds = 100;
            const long sampleDownloadBytes = 1000L;
            const long sampleUploadBytes = 500L;

            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-background",
                "Background Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            long expectedDownloadBytes = 0L;
            long expectedUploadBytes = 0L;
            double worstMilliseconds = 0D;

            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                Stopwatch window = Stopwatch.StartNew();
                int sampleCount = (lockDurationSeconds * 1000) / sampleIntervalMilliseconds;

                for (int i = 0; i < sampleCount; i++)
                {
                    Stopwatch sample = Stopwatch.StartNew();
                    AssertTrue(
                        log.QueueUsage(settings, sampleDownloadBytes, sampleUploadBytes),
                        "A measurement sample should be queued while the usage file is locked.");
                    log.RequestFlush();
                    sample.Stop();

                    if (sample.Elapsed.TotalMilliseconds > worstMilliseconds)
                    {
                        worstMilliseconds = sample.Elapsed.TotalMilliseconds;
                    }

                    expectedDownloadBytes += sampleDownloadBytes;
                    expectedUploadBytes += sampleUploadBytes;

                    int remainingMilliseconds = ((i + 1) * sampleIntervalMilliseconds) - (int)window.ElapsedMilliseconds;
                    if (remainingMilliseconds > 0)
                    {
                        Thread.Sleep(remainingMilliseconds);
                    }
                }

                while (window.Elapsed.TotalSeconds < lockDurationSeconds)
                {
                    Thread.Sleep(50);
                }
            }

            AssertTrue(
                worstMilliseconds < 50D,
                string.Format(
                    "A usage measurement event must stay below 50 ms while the usage file is locked. Worst={0:0.0} ms.",
                    worstMilliseconds));

            AssertTrue(
                WaitForPendingUsage(log, 20000),
                "Pending usage records should be written after the file lock is released.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(
                expectedDownloadBytes,
                summaries.Daily.DownloadBytes,
                "Download bytes measured during the lock should be stored exactly once.");
            AssertEqual(
                expectedUploadBytes,
                summaries.Daily.UploadBytes,
                "Upload bytes measured during the lock should be stored exactly once.");

            AssertTrue(
                log.Shutdown(TimeSpan.FromSeconds(5)),
                "Shutdown should succeed after the background flush caught up.");
        }

        private static void TestTrafficUsageBackgroundFlushHandlesConcurrentWriters()
        {
            const int writerCount = 4;
            const int samplesPerWriter = 250;

            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-concurrent",
                "Concurrent Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            Exception writerFailure = null;
            Thread[] writers = new Thread[writerCount];

            for (int writerIndex = 0; writerIndex < writerCount; writerIndex++)
            {
                writers[writerIndex] = new Thread(delegate()
                {
                    try
                    {
                        for (int i = 0; i < samplesPerWriter; i++)
                        {
                            if (!log.QueueUsage(settings, 100L, 50L))
                            {
                                throw new InvalidOperationException("Concurrent usage sample was rejected.");
                            }

                            log.RequestFlush();
                        }
                    }
                    catch (Exception ex)
                    {
                        writerFailure = ex;
                    }
                });
                writers[writerIndex].Start();
            }

            for (int writerIndex = 0; writerIndex < writerCount; writerIndex++)
            {
                writers[writerIndex].Join();
            }

            AssertTrue(writerFailure == null, "Concurrent usage writers must not fail: " + writerFailure);

            AssertTrue(
                log.Shutdown(TimeSpan.FromSeconds(10)),
                "Shutdown should flush all concurrently queued usage records.");

            AssertEqual(0, log.PendingRecordCount, "No usage record should stay pending after shutdown.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(
                (long)(writerCount * samplesPerWriter * 100),
                summaries.Daily.DownloadBytes,
                "Concurrent writers must not duplicate or lose download bytes.");
            AssertEqual(
                (long)(writerCount * samplesPerWriter * 50),
                summaries.Daily.UploadBytes,
                "Concurrent writers must not duplicate or lose upload bytes.");

            string[] storedLines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
            AssertEqual(
                writerCount * samplesPerWriter,
                storedLines.Length,
                "Every concurrently queued usage record should be stored exactly once.");
        }

        private static void TestTrafficUsageSummariesStayConsistentDuringBackgroundFlush()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-statistics",
                "Statistics Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 200; i++)
            {
                AssertTrue(log.QueueUsage(settings, 10L, 5L), "Statistics sample should be queued.");
            }

            log.RequestFlush();

            long previousTotalBytes = -1L;
            for (int i = 0; i < 100; i++)
            {
                long currentTotalBytes = log.GetSummaries(settings).Daily.TotalBytes;
                AssertTrue(
                    currentTotalBytes >= previousTotalBytes,
                    "Daily totals must never decrease while a background flush is running.");
                previousTotalBytes = currentTotalBytes;
                Thread.Sleep(5);
            }

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should flush statistics samples.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(2000L, summaries.Daily.DownloadBytes, "Statistics download sum should match the queued samples.");
            AssertEqual(1000L, summaries.Daily.UploadBytes, "Statistics upload sum should match the queued samples.");
        }

        private static void TestTrafficUsageClearAllWaitsForBackgroundFlush()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-clear",
                "Clear Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 100; i++)
            {
                AssertTrue(log.QueueUsage(settings, 10L, 1L), "Clear test sample should be queued.");
            }

            log.RequestFlush();

            AssertTrue(log.ClearAll(), "Clearing usage data must succeed while a flush is running.");
            AssertEqual(0, log.PendingRecordCount, "Clearing must also discard pending usage records.");
            AssertTrue(!File.Exists(TrafficUsageLog.GetUsageFilePath()), "The active usage file should be gone after clearing.");
            AssertEqual(0L, log.GetSummaries(settings).Daily.TotalBytes, "Totals should be zero right after clearing.");

            for (int i = 0; i < 5; i++)
            {
                AssertTrue(log.QueueUsage(settings, 7L, 3L), "Usage after clearing should be queued again.");
            }

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should flush usage recorded after clearing.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(35L, summaries.Daily.DownloadBytes, "Download bytes after clearing should be stored exactly once.");
            AssertEqual(15L, summaries.Daily.UploadBytes, "Upload bytes after clearing should be stored exactly once.");
        }

        private static void TestTrafficUsageShutdownFlushesPendingRecords()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-shutdown",
                "Shutdown Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 5; i++)
            {
                AssertTrue(log.QueueUsage(settings, 11L, 13L), "Shutdown test sample should be queued.");
            }

            AssertTrue(
                log.Shutdown(TimeSpan.FromSeconds(5)),
                "Shutdown should flush pending usage records that were never requested for background flush.");

            AssertEqual(0, log.PendingRecordCount, "Shutdown must not leave pending usage records behind.");

            string[] storedLines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
            AssertEqual(5, storedLines.Length, "Shutdown should store every pending usage record exactly once.");
        }

        private static void TestTrafficUsageShutdownKeepsPendingDataWhenFileIsLocked()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue",
                "Rescue Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            bool shutdownResult;

            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                for (int i = 0; i < 3; i++)
                {
                    AssertTrue(log.QueueUsage(settings, 20L, 30L), "Rescue test sample should be queued.");
                }

                shutdownResult = log.Shutdown(TimeSpan.FromSeconds(2));
            }

            AssertTrue(
                shutdownResult,
                "Shutdown should report that pending usage data was preserved in the rescue file.");
            AssertEqual(0, log.PendingRecordCount, "Rescued usage records should no longer be pending.");

            string rescuePath = TrafficUsageLog.GetUsageRescueFilePath();
            AssertTrue(File.Exists(rescuePath), "A rescue file should be written when the usage file cannot be written at shutdown.");

            string[] rescueLines = File.ReadAllLines(rescuePath);
            AssertEqual(3, rescueLines.Length, "The rescue file should contain every pending usage record.");
        }

        private static bool WaitForPendingUsage(TrafficUsageLog log, int timeoutMilliseconds)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            while (elapsed.ElapsedMilliseconds < timeoutMilliseconds)
            {
                if (log.PendingRecordCount == 0)
                {
                    return true;
                }

                Thread.Sleep(50);
            }

            return log.PendingRecordCount == 0;
        }

        private static void TestTrafficUsageRescueFileIsImportedOnStartup()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue-start",
                "Rescue Start Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            // Drei identische Zeilen: echte Datensaetze mit gleichem Zeitstempel duerfen
            // nicht zu einem Eintrag zusammengefasst werden.
            string repeatedLine = CreateRescueLine("adapter-rescue-start", 100L, 50L, 2);
            string[] rescuedLines = new string[]
            {
                repeatedLine,
                repeatedLine,
                repeatedLine,
                CreateRescueLine("adapter-rescue-start", 100L, 50L, 4),
                CreateRescueLine("adapter-rescue-start", 100L, 50L, 1)
            };

            WriteRescueFile(rescuedLines);
            WriteRescueTransactionFile(rescuedLines.Length, BuildRescuePayload(rescuedLines), -1L);

            TrafficUsageLog log = new TrafficUsageLog();
            log.RequestRescueImport();

            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 15000),
                "The rescue file should be imported and removed by the background worker.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(500L, summaries.Daily.DownloadBytes, "Rescued download bytes should appear in the daily summary.");
            AssertEqual(250L, summaries.Daily.UploadBytes, "Rescued upload bytes should appear in the daily summary.");

            string[] storedLines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
            AssertEqual(5, storedLines.Length, "Every rescued record should be stored exactly once.");
            AssertEqual(3, storedLines.Count(line => line == repeatedLine), "Identical rescued records must be imported one by one.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the rescue import.");
        }

        private static void TestTrafficUsageRescueImportIsIdempotent()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue-repeat",
                "Rescue Repeat Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string[] rescuedLines = new string[]
            {
                CreateRescueLine("adapter-rescue-repeat", 100L, 50L, 3),
                CreateRescueLine("adapter-rescue-repeat", 100L, 50L, 2),
                CreateRescueLine("adapter-rescue-repeat", 100L, 50L, 1)
            };

            // Simuliert einen Abbruch nach dem Anhaengen, aber vor dem Loeschen der
            // Rettungsdatei: Die Transaktion belegt die Position des Anhangs.
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), rescuedLines);
            WriteRescueFile(rescuedLines);
            WriteRescueTransactionFile(rescuedLines.Length, BuildRescuePayload(rescuedLines), 0L);

            TrafficUsageLog firstLog = new TrafficUsageLog();
            firstLog.RequestRescueImport();
            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 15000),
                "The already imported rescue file should be removed without appending duplicates.");
            AssertEqual(3, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Rescued records must not be appended twice.");

            // Simuliert einen weiteren Neustart ohne Rettungsdatei.
            TrafficUsageLog secondLog = new TrafficUsageLog();
            secondLog.RequestRescueImport();
            Thread.Sleep(1500);

            TrafficUsageSummaries summaries = secondLog.GetSummaries(settings);
            AssertEqual(300L, summaries.Daily.DownloadBytes, "Repeated restarts must not duplicate rescued download bytes.");
            AssertEqual(150L, summaries.Daily.UploadBytes, "Repeated restarts must not duplicate rescued upload bytes.");
            AssertEqual(3, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Repeated restarts must keep exactly one copy of each rescued record.");

            AssertTrue(firstLog.Shutdown(TimeSpan.FromSeconds(5)), "First log should shut down cleanly.");
            AssertTrue(secondLog.Shutdown(TimeSpan.FromSeconds(5)), "Second log should shut down cleanly.");
        }

        private static void TestTrafficUsageRescueImportKeepsDataWhenTargetIsLocked()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue-locked",
                "Rescue Locked Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string[] lockedLines = new string[]
            {
                CreateRescueLine("adapter-rescue-locked", 10L, 5L, 3),
                CreateRescueLine("adapter-rescue-locked", 10L, 5L, 2),
                CreateRescueLine("adapter-rescue-locked", 10L, 5L, 1)
            };

            WriteRescueFile(lockedLines);
            WriteRescueTransactionFile(lockedLines.Length, BuildRescuePayload(lockedLines), -1L);

            TrafficUsageLog log = new TrafficUsageLog();

            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                log.RequestRescueImport();
                Thread.Sleep(3000);

                AssertTrue(
                    File.Exists(TrafficUsageLog.GetUsageRescueFilePath()),
                    "A failed rescue import must keep the rescue file.");
            }

            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 20000),
                "The rescue file should be imported after the usage file is writable again.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(30L, summaries.Daily.DownloadBytes, "Rescued bytes should be imported exactly once after the lock is released.");
            AssertEqual(15L, summaries.Daily.UploadBytes, "Rescued bytes should be imported exactly once after the lock is released.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the delayed rescue import.");
        }

        private static void TestTrafficUsageRescueImportPreservesInvalidLines()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue-invalid",
                "Rescue Invalid Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string[] validRescueLines = new string[]
            {
                CreateRescueLine("adapter-rescue-invalid", 20L, 10L, 3),
                CreateRescueLine("adapter-rescue-invalid", 20L, 10L, 2),
                CreateRescueLine("adapter-rescue-invalid", 20L, 10L, 1)
            };

            WriteRescueFile(
                validRescueLines[0],
                "abgeschnittene-zeile-ohne-format",
                validRescueLines[1],
                validRescueLines[2]);
            WriteRescueTransactionFile(validRescueLines.Length, BuildRescuePayload(validRescueLines), -1L);

            TrafficUsageLog log = new TrafficUsageLog();
            log.RequestRescueImport();

            bool invalidLineKept = WaitForCondition(delegate()
            {
                if (!File.Exists(TrafficUsageLog.GetUsageRescueFilePath()))
                {
                    return false;
                }

                string[] remainingLines = File.ReadAllLines(TrafficUsageLog.GetUsageRescueFilePath());
                return remainingLines.Length == 1 && remainingLines[0] == "abgeschnittene-zeile-ohne-format";
            }, 15000);

            AssertTrue(invalidLineKept, "Unreadable rescue lines should stay in the rescue file.");
            AssertEqual(3, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Valid rescue lines should be imported exactly once.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(60L, summaries.Daily.DownloadBytes, "Valid rescued bytes should be counted.");
            AssertEqual(30L, summaries.Daily.UploadBytes, "Valid rescued bytes should be counted.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after importing valid rescue lines.");
        }

        private static void TestTrafficUsageShutdownUsesNewGenerationWhenRescueFileIsLocked()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue-blocked",
                "Rescue Blocked Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 3; i++)
            {
                AssertTrue(log.QueueUsage(settings, 40L, 20L), "Blocked rescue test sample should be queued.");
            }

            File.WriteAllText(TrafficUsageLog.GetUsageRescueFilePath(), string.Empty);
            bool shutdownResult;

            using (FileStream usageLock = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            using (FileStream rescueLock = new FileStream(
                TrafficUsageLog.GetUsageRescueFilePath(),
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                shutdownResult = log.Shutdown(TimeSpan.FromSeconds(2));
            }

            AssertTrue(
                shutdownResult,
                "Shutdown should rescue the records into a new generation when the fixed rescue file is locked.");
            AssertEqual(0, log.PendingRecordCount, "Rescued records should no longer be pending.");
            AssertEqual(3, CountRescueLines(), "All pending records must be preserved in a rescue file.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "A second shutdown should succeed after the files are writable again.");

            TrafficUsageLog importLog = new TrafficUsageLog();
            importLog.RequestRescueImport();
            AssertTrue(WaitForRescueFilesRemoved(15000), "All rescue generations should be imported.");

            AssertEqual(3, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Every rescued record should be stored exactly once.");
            TrafficUsageSummaries summaries = importLog.GetSummaries(settings);
            AssertEqual(120L, summaries.Daily.DownloadBytes, "Rescued download bytes should be counted.");
            AssertEqual(60L, summaries.Daily.UploadBytes, "Rescued upload bytes should be counted.");

            AssertTrue(importLog.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the import.");
        }

        private static void TestTrafficUsageShutdownReportsFailureWhenWorkerTimeoutIsExceeded()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-shutdown-timeout",
                "Shutdown Timeout Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 100; i++)
            {
                AssertTrue(log.QueueUsage(settings, 3L, 2L), "Timeout test sample should be queued.");
            }

            bool immediateShutdownResult;

            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                log.RequestFlush();
                Thread.Sleep(200);

                // Der Hintergrundauftrag haengt in der Wiederholung auf der gesperrten Datei.
                immediateShutdownResult = log.Shutdown(TimeSpan.Zero);
            }

            AssertTrue(
                !immediateShutdownResult,
                "Shutdown must not report success while the background worker is still running.");

            AssertTrue(
                log.Shutdown(TimeSpan.FromSeconds(10)),
                "A second shutdown after the lock is released should store the pending records.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(300L, summaries.Daily.DownloadBytes, "Records touched by a worker timeout must still be stored exactly once.");
            AssertEqual(200L, summaries.Daily.UploadBytes, "Records touched by a worker timeout must still be stored exactly once.");
            AssertEqual(100, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "No duplicate records may be written after a worker timeout.");
        }

        private static void TestTrafficUsageExportDuringBackgroundFlush()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            string exportPath = Path.Combine(BaseDirectory, "usage-export-background.csv");
            CleanupFile(exportPath);

            MonitorSettings settings = new MonitorSettings(
                "adapter-export-flush",
                "Export Flush Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 500; i++)
            {
                AssertTrue(log.QueueUsage(settings, 10L, 5L), "Export test sample should be queued.");
            }

            log.RequestFlush();
            AssertTrue(log.ExportCsv(settings, "Export Flush Adapter", exportPath), "CSV export should succeed while a background flush is running.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(10)), "Shutdown should flush the export test samples.");

            string[] csvLines = File.ReadAllLines(exportPath);
            AssertEqual(501, csvLines.Length, "CSV export during a background flush must contain every record exactly once.");

            long exportDownloadBytes = 0L;
            long exportUploadBytes = 0L;
            for (int i = 1; i < csvLines.Length; i++)
            {
                string[] columns = csvLines[i].Split(';');
                exportDownloadBytes += long.Parse(columns[3], System.Globalization.CultureInfo.InvariantCulture);
                exportUploadBytes += long.Parse(columns[4], System.Globalization.CultureInfo.InvariantCulture);
            }

            AssertEqual(5000L, exportDownloadBytes, "Exported download bytes must match the queued samples.");
            AssertEqual(2500L, exportUploadBytes, "Exported upload bytes must match the queued samples.");

            CleanupFile(exportPath);
        }

        private static void TestTrafficUsageRescueImportKeepsIndependentIdenticalRecords()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-identical",
                "Identical Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog rescueLog = new TrafficUsageLog();
            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                AssertTrue(rescueLog.QueueUsage(settings, 50L, 25L), "Identical-record sample should be queued.");
                AssertTrue(rescueLog.Shutdown(TimeSpan.FromSeconds(2)), "Shutdown should rescue the pending sample.");
            }

            string[] rescuedLines = File.ReadAllLines(TrafficUsageLog.GetUsageRescueFilePath());
            AssertEqual(1, rescuedLines.Length, "The rescue file should contain the pending record.");

            // Ein unabhaengig entstandener Datensatz mit vollstaendig identischem Inhalt.
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), rescuedLines);

            TrafficUsageLog importLog = new TrafficUsageLog();
            importLog.RequestRescueImport();
            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 15000),
                "The rescue file should be imported and removed.");

            string[] storedLines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
            AssertEqual(2, storedLines.Length, "An independent identical record must not be discarded as a duplicate.");
            AssertEqual(rescuedLines[0], storedLines[0], "The existing record should stay unchanged.");
            AssertEqual(rescuedLines[0], storedLines[1], "The rescued identical record should be appended.");

            TrafficUsageSummaries summaries = importLog.GetSummaries(settings);
            AssertEqual(100L, summaries.Daily.DownloadBytes, "Both identical records must be counted.");
            AssertEqual(50L, summaries.Daily.UploadBytes, "Both identical records must be counted.");

            TrafficUsageLog restartLog = new TrafficUsageLog();
            restartLog.RequestRescueImport();
            Thread.Sleep(1500);
            AssertEqual(2, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "A restart must not append the record again.");

            AssertTrue(importLog.Shutdown(TimeSpan.FromSeconds(5)), "Import log should shut down cleanly.");
            AssertTrue(restartLog.Shutdown(TimeSpan.FromSeconds(5)), "Restart log should shut down cleanly.");
        }

        private static void TestTrafficUsageRescueImportResumesAfterInterruptedAppend()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-resume",
                "Resume Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string existingLine = CreateRescueLine("adapter-resume", 1L, 1L, 30);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { existingLine });
            long offset = new FileInfo(TrafficUsageLog.GetUsageFilePath()).Length;

            string[] rescueLines = new string[]
            {
                CreateRescueLine("adapter-resume", 30L, 20L, 3),
                CreateRescueLine("adapter-resume", 30L, 20L, 2)
            };

            // Transaktion wurde vor dem Anhang geschrieben, der Anhang selbst fehlt.
            WriteRescueFile(rescueLines);
            WriteRescueTransactionFile(rescueLines.Length, BuildRescuePayload(rescueLines), offset);

            TrafficUsageLog log = new TrafficUsageLog();
            log.RequestRescueImport();
            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 15000),
                "An interrupted append should be completed on the next start.");

            string[] storedLines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
            AssertEqual(3, storedLines.Length, "The interrupted append must be completed exactly once.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(61L, summaries.Daily.DownloadBytes, "Existing and rescued bytes must be counted.");
            AssertEqual(41L, summaries.Daily.UploadBytes, "Existing and rescued bytes must be counted.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the resumed import.");
        }

        private static void TestTrafficUsageRescueImportBlocksRotation()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rotation",
                "Rotation Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string oldLine = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}|adapter-rotation|1000|500",
                DateTime.UtcNow.AddDays(-400).ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            string recentLine = CreateRescueLine("adapter-rotation", 10L, 5L, 5);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { oldLine, recentLine });

            string[] rescueLines = new string[] { CreateRescueLine("adapter-rotation", 20L, 10L, 2) };
            WriteRescueFile(rescueLines);
            WriteRescueTransactionFile(rescueLines.Length, BuildRescuePayload(rescueLines), -1L);

            TrafficUsageLog log = new TrafficUsageLog();

            // Solange die Transaktion offen ist, darf die Rotation die Byteposition nicht verschieben.
            log.GetSummaries(settings);
            AssertTrue(
                File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Contains(oldLine),
                "Rotation must not run while a rescue transaction is unresolved.");

            log.RequestRescueImport();
            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 15000),
                "The rescue file should be imported after the rotation check.");

            log.GetSummaries(settings);
            AssertTrue(
                !File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Contains(oldLine),
                "Rotation should archive the old record once the transaction is resolved.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the rotation test.");
        }

        private static void TestTrafficUsageRescueMergeOnRepeatedShutdown()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-merge",
                "Merge Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog firstLog = new TrafficUsageLog();
            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                AssertTrue(firstLog.QueueUsage(settings, 60L, 30L), "First rescue sample should be queued.");
                AssertTrue(firstLog.Shutdown(TimeSpan.FromSeconds(2)), "First shutdown should rescue the sample.");
            }

            TrafficUsageLog secondLog = new TrafficUsageLog();
            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                AssertTrue(secondLog.QueueUsage(settings, 40L, 20L), "Second rescue sample should be queued.");
                AssertTrue(secondLog.Shutdown(TimeSpan.FromSeconds(2)), "Second shutdown should rescue the sample as well.");
            }

            AssertEqual(2, TrafficUsageLog.EnumerateRescueFilePaths().Count, "Each rescue generation must keep its own transaction file.");
            AssertEqual(2, CountRescueLines(), "Both rescue generations must be kept.");

            TrafficUsageLog importLog = new TrafficUsageLog();
            importLog.RequestRescueImport();
            AssertTrue(
                WaitForRescueFilesRemoved(15000),
                "All rescue generations should be imported.");

            AssertEqual(2, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Both rescued records should be stored exactly once.");

            TrafficUsageSummaries summaries = importLog.GetSummaries(settings);
            AssertEqual(100L, summaries.Daily.DownloadBytes, "Rescued bytes must be counted exactly once.");
            AssertEqual(50L, summaries.Daily.UploadBytes, "Rescued bytes must be counted exactly once.");

            AssertTrue(importLog.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the rescue test.");
        }

        private static void TestTrafficUsageShutdownKeepsOpenTransactionSeparate()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-open-tx",
                "Open Transaction Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            // Zustand: Die erste Transaktion wurde bereits angehaengt, das Aufraeumen steht aus.
            string firstLine = CreateRescueLine("adapter-open-tx", 50L, 25L, 5);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { firstLine });
            WriteRescueFile(firstLine);
            WriteRescueTransactionFile(1, BuildRescuePayload(firstLine), 0L);

            TrafficUsageLog log = new TrafficUsageLog();
            bool rescueResult;

            using (FileStream lockStream = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                AssertTrue(log.QueueUsage(settings, 60L, 30L), "New sample should be queued while a transaction is open.");
                rescueResult = log.Shutdown(TimeSpan.FromSeconds(2));
            }

            AssertTrue(rescueResult, "New data must be rescued even while a transaction is open.");
            AssertEqual(0, log.PendingRecordCount, "Rescued records should no longer be pending.");
            AssertEqual(2, TrafficUsageLog.EnumerateRescueFilePaths().Count, "The open transaction must stay separate from the new generation.");
            AssertEqual(2, CountRescueLines(), "Both the open and the newly rescued records must be present.");
            AssertEqual(1, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "The locked usage file must stay unchanged.");

            TrafficUsageLog importLog = new TrafficUsageLog();
            importLog.RequestRescueImport();
            AssertTrue(WaitForRescueFilesRemoved(20000), "Both rescue transactions should be imported.");

            AssertEqual(2, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Open and new records must be stored exactly once.");

            TrafficUsageSummaries summaries = importLog.GetSummaries(settings);
            AssertEqual(110L, summaries.Daily.DownloadBytes, "The open transaction must not be booked twice.");
            AssertEqual(55L, summaries.Daily.UploadBytes, "The open transaction must not be booked twice.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "First log should shut down cleanly.");
            AssertTrue(importLog.Shutdown(TimeSpan.FromSeconds(5)), "Import log should shut down cleanly.");
        }

        private static void TestTrafficUsageRescueDeleteFailureKeepsTransaction()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-delete",
                "Delete Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string line = CreateRescueLine("adapter-delete", 70L, 35L, 3);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { line });
            WriteRescueFile(line);
            WriteRescueTransactionFile(1, BuildRescuePayload(line), 0L);

            TrafficUsageLog log = new TrafficUsageLog();
            using (FileStream readLock = new FileStream(
                TrafficUsageLog.GetUsageRescueFilePath(),
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read))
            {
                log.RequestRescueImport();
                Thread.Sleep(3000);

                AssertTrue(File.Exists(TrafficUsageLog.GetUsageRescueFilePath()), "The locked rescue file must stay.");
                AssertTrue(
                    File.Exists(TrafficUsageLog.GetUsageRescueTransactionFilePath()),
                    "The transaction proof must stay while the rescue file cannot be removed.");
                AssertEqual(1, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "The import must not append twice.");
            }

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Log should shut down cleanly.");

            TrafficUsageLog cleanupLog = new TrafficUsageLog();
            cleanupLog.RequestRescueImport();
            AssertTrue(WaitForRescueFilesRemoved(20000), "The rescue file should be cleaned up after the lock is released.");

            AssertEqual(1, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "Cleanup must not append the record again.");

            TrafficUsageSummaries summaries = cleanupLog.GetSummaries(settings);
            AssertEqual(70L, summaries.Daily.DownloadBytes, "The record must be counted exactly once.");
            AssertEqual(35L, summaries.Daily.UploadBytes, "The record must be counted exactly once.");

            AssertTrue(cleanupLog.Shutdown(TimeSpan.FromSeconds(5)), "Cleanup log should shut down cleanly.");
        }

        private static void TestTrafficUsageUnstoredUsageMessage()
        {
            string withCount = TrafficUsageLog.DescribeUnstoredUsage(7);
            AssertTrue(withCount.Length > 0, "The unstored-usage message must not be empty.");
            AssertTrue(withCount.Contains("7"), "The message must name the number of unstored records.");

            string withoutCount = TrafficUsageLog.DescribeUnstoredUsage(0);
            AssertTrue(withoutCount.Length > 0, "The unstored-usage message must not be empty.");
            AssertTrue(withoutCount != withCount, "The message must distinguish known and unknown record counts.");
        }

        private static int CountRescueLines()
        {
            int total = 0;
            foreach (string path in TrafficUsageLog.EnumerateRescueFilePaths())
            {
                total += File.ReadAllLines(path).Length;
            }

            return total;
        }

        private static bool WaitForRescueFilesRemoved(int timeoutMilliseconds)
        {
            return WaitForCondition(
                delegate() { return TrafficUsageLog.EnumerateRescueFilePaths().Count == 0; },
                timeoutMilliseconds);
        }

        private static byte[] BuildRescuePayload(params string[] lines)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                builder.Append(lines[i]);
                builder.Append("\r\n");
            }

            return new UTF8Encoding(false).GetBytes(builder.ToString());
        }

        private static string ComputeRescuePayloadHash(byte[] payload)
        {
            using (System.Security.Cryptography.SHA256 sha256 = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(payload);
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2"));
                }

                return builder.ToString();
            }
        }

        private static void WriteRescueTransactionFile(int lineCount, byte[] payload, long targetOffset)
        {
            File.WriteAllLines(
                TrafficUsageLog.GetUsageRescueTransactionFilePath(),
                new string[]
                {
                    "version=1",
                    "lineCount=" + lineCount.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "payloadBytes=" + payload.Length.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    "payloadSha256=" + ComputeRescuePayloadHash(payload),
                    "targetOffset=" + targetOffset.ToString(System.Globalization.CultureInfo.InvariantCulture)
                });
        }

        private static void WriteRescueFile(params string[] lines)
        {
            File.WriteAllLines(TrafficUsageLog.GetUsageRescueFilePath(), lines);
        }

        private static string CreateRescueLine(string adapterKey, long downloadBytes, long uploadBytes, int secondsAgo)
        {
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}",
                DateTime.UtcNow.AddSeconds(-secondsAgo).ToString("o", System.Globalization.CultureInfo.InvariantCulture),
                adapterKey,
                downloadBytes,
                uploadBytes);
        }

        private static bool WaitForFileRemoved(string path, int timeoutMilliseconds)
        {
            return WaitForCondition(delegate() { return !File.Exists(path); }, timeoutMilliseconds);
        }

        private static bool WaitForCondition(Func<bool> condition, int timeoutMilliseconds)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            while (elapsed.ElapsedMilliseconds < timeoutMilliseconds)
            {
                if (condition())
                {
                    return true;
                }

                Thread.Sleep(50);
            }

            return condition();
        }

        private static void TestTrafficUsageMaintenanceSkipsFullScanForRecentFile()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-maint-small",
                "Maintenance Small Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 12; i++)
            {
                AssertTrue(log.QueueUsage(settings, 10L, 5L), "Maintenance test sample should be queued.");
                AssertTrue(log.FlushPending(), "Maintenance test sample should flush.");
            }

            AssertEqual(0, log.RotationScanCount, "Flushing a small recent usage file must not trigger a full file scan.");
            AssertEqual(0L, log.RotationScanBytes, "No bytes should be scanned for a small recent usage file.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(120L, summaries.Daily.DownloadBytes, "Sums must stay correct without maintenance scans.");
            AssertEqual(60L, summaries.Daily.UploadBytes, "Sums must stay correct without maintenance scans.");
            AssertEqual(12, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "All flushed records must be stored.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the maintenance test.");
        }

        private static void TestTrafficUsageMaintenanceScansLargeFileOnlyOnce()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-maint-large",
                "Maintenance Large Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            const int existingRecords = 60000;
            string timestamp = DateTime.UtcNow.AddMinutes(-5).ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            StringBuilder builder = new StringBuilder(existingRecords * 64);
            for (int i = 0; i < existingRecords; i++)
            {
                builder.Append(timestamp).Append("|adapter-maint-large|1|1\r\n");
            }

            File.WriteAllText(TrafficUsageLog.GetUsageFilePath(), builder.ToString(), new UTF8Encoding(false));
            long fileBytes = new FileInfo(TrafficUsageLog.GetUsageFilePath()).Length;
            AssertTrue(fileBytes > 2L * 1024L * 1024L, "The test file must exceed the size limit.");

            TrafficUsageLog log = new TrafficUsageLog();
            for (int i = 0; i < 10; i++)
            {
                AssertTrue(log.QueueUsage(settings, 10L, 5L), "Large-file sample should be queued.");
                AssertTrue(log.FlushPending(), "Large-file sample should flush.");
            }

            AssertEqual(1, log.RotationScanCount, "An oversized file must be analysed at most once, not on every flush.");
            AssertTrue(log.RotationScanBytes >= fileBytes, "The single scan must cover the oversized file.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(existingRecords + 100L, summaries.Daily.DownloadBytes, "Sums must stay correct with a large usage file.");
            AssertEqual(existingRecords + 50L, summaries.Daily.UploadBytes, "Sums must stay correct with a large usage file.");
            AssertEqual(existingRecords + 10, File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length, "No record may be lost.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the large-file test.");
        }

        private static void TestTrafficUsageMaintenanceRotatesRecordsOlderThanRetention()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-maint-rotate",
                "Maintenance Rotate Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string oldLine = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}|adapter-maint-rotate|1000|500",
                DateTime.UtcNow.AddDays(-400).ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            string recentLine = CreateRescueLine("adapter-maint-rotate", 10L, 5L, 5);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { oldLine, recentLine });

            TrafficUsageLog log = new TrafficUsageLog();
            TrafficUsageSummaries summaries = log.GetSummaries(settings);

            AssertEqual(1, log.RotationScanCount, "Records older than retention must trigger one full scan.");
            AssertTrue(
                !File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Contains(oldLine),
                "Old records must be rotated out of the active file.");
            AssertTrue(
                Directory.GetFiles(BaseDirectory, "Verbrauch.archiv.*.txt.gz", SearchOption.TopDirectoryOnly).Length > 0,
                "Rotated records must be archived and compressed.");
            AssertEqual(10L, summaries.Daily.DownloadBytes, "Only the recent record must count for the day.");

            log.GetSummaries(settings);
            AssertEqual(1, log.RotationScanCount, "A second maintenance pass must not rescan the file.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the rotation test.");
        }

        private static void TestTrafficUsageMaintenanceRunsAfterRescueImportOfOldRecords()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-maint-import",
                "Maintenance Import Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string recentLine = CreateRescueLine("adapter-maint-import", 10L, 5L, 5);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { recentLine });

            string oldRescuedLine = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}|adapter-maint-import|20|10",
                DateTime.UtcNow.AddDays(-400).ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            WriteRescueFile(oldRescuedLine);
            WriteRescueTransactionFile(1, BuildRescuePayload(oldRescuedLine), -1L);

            TrafficUsageLog log = new TrafficUsageLog();
            log.RequestRescueImport();
            AssertTrue(WaitForRescueFilesRemoved(15000), "The rescued record should be imported.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);

            AssertEqual(1, log.RotationScanCount, "Imported old records must trigger a rotation scan.");
            AssertTrue(
                !File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Contains(oldRescuedLine),
                "Imported old records must be rotated into the archive.");
            AssertEqual(10L, summaries.Daily.DownloadBytes, "Only the recent record must count for the day.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the import/rotation test.");
        }

        private static void TestTrafficUsageSanitizesAdapterKeySeparator()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter|pipe",
                "Pipe Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            try
            {
                AssertTrue(log.QueueUsage(settings, 5L, 7L), "A sample with a separator in the adapter key should still be queued.");
                AssertTrue(log.FlushPending(), "Flushing a sanitized adapter key should succeed.");

                string[] lines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
                AssertEqual(1, lines.Length, "Exactly one record should be written.");
                AssertEqual(4, lines[0].Split('|').Length, "An adapter key must never add record separators.");

                TrafficUsageSummaries summaries = log.GetSummaries(settings);
                AssertEqual(5L, summaries.Daily.DownloadBytes, "The sanitized record must count for download bytes.");
                AssertEqual(7L, summaries.Daily.UploadBytes, "The sanitized record must count for upload bytes.");
                AssertTrue(!summaries.IsIncomplete, "Reading a valid file must not be flagged as incomplete.");
            }
            finally
            {
                log.Shutdown(TimeSpan.FromSeconds(5));
            }
        }

        private static void TestTrafficUsageWeeklyStartIgnoresSystemRegion()
        {
            System.Globalization.CultureInfo previousCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                // en-US beginnt die Woche am Sonntag; die Auswertung muss trotzdem Montag liefern.
                Thread.CurrentThread.CurrentCulture = new System.Globalization.CultureInfo("en-US");
                DateTime wednesday = new DateTime(2026, 11, 25, 14, 30, 0, DateTimeKind.Local);
                AssertEqual(
                    "23.11.2026 00:00:00",
                    TrafficUsageFormatter.FormatPeriodStart(wednesday, TrafficUsagePeriod.Weekly),
                    "The weekly period must start on Monday regardless of the system region.");
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = previousCulture;
            }
        }

        private static void TestTrafficUsageSummariesFlagBrokenCompressedArchive()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-broken-gz",
                "Broken Archive Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            File.WriteAllLines(
                TrafficUsageLog.GetUsageFilePath(),
                new string[] { CreateRescueLine("adapter-broken-gz", 10L, 5L, 5) });

            string brokenArchivePath = Path.Combine(BaseDirectory, "Verbrauch.archiv.2026-06.txt.gz");
            File.WriteAllBytes(brokenArchivePath, new byte[] { 1, 2, 3, 4, 5, 6, 7 });

            TrafficUsageLog log = new TrafficUsageLog();
            try
            {
                TrafficUsageSummaries summaries = log.GetSummaries(settings);

                AssertTrue(summaries.IsIncomplete, "A broken compressed archive must be reported as incomplete.");
                AssertEqual(10L, summaries.Daily.DownloadBytes, "The readable active file must still be counted.");
                AssertEqual(5L, summaries.Daily.UploadBytes, "The readable active file must still be counted.");
            }
            finally
            {
                log.Shutdown(TimeSpan.FromSeconds(5));
                CleanupFile(brokenArchivePath);
            }
        }

        private static void TestTrafficUsageRotationMovesInvalidLinesToArchive()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-invalid-rotate",
                "Invalid Rotate Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string oldLine = string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "{0}|adapter-invalid-rotate|1000|500",
                DateTime.UtcNow.AddDays(-400).ToString("o", System.Globalization.CultureInfo.InvariantCulture));
            string invalidLine = "unbrauchbar|zu|viele|felder|hier";
            string recentLine = CreateRescueLine("adapter-invalid-rotate", 10L, 5L, 5);
            File.WriteAllLines(
                TrafficUsageLog.GetUsageFilePath(),
                new string[] { oldLine, invalidLine, recentLine });

            TrafficUsageLog log = new TrafficUsageLog();
            try
            {
                log.GetSummaries(settings);

                string[] activeLines = File.ReadAllLines(TrafficUsageLog.GetUsageFilePath());
                AssertTrue(
                    !activeLines.Contains(invalidLine),
                    "Invalid lines must not stay in the active usage file forever.");

                string archivePath = TrafficUsageLog.GetUsageArchiveFilePath();
                AssertTrue(File.Exists(archivePath), "The archive file must exist after the rotation.");
                AssertTrue(
                    File.ReadAllLines(archivePath).Contains(invalidLine),
                    "Invalid lines must be preserved in the archive instead of being deleted.");
            }
            finally
            {
                log.Shutdown(TimeSpan.FromSeconds(5));
            }
        }

        private static void TestTrafficUsageClearAllReportsLockedFile()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupCompressedUsageArchives();

            string originalLine = CreateRescueLine("adapter-clear-locked", 10L, 5L, 5);
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new string[] { originalLine });

            TrafficUsageLog log = new TrafficUsageLog();
            try
            {
                using (new FileStream(
                    TrafficUsageLog.GetUsageFilePath(),
                    FileMode.Open,
                    FileAccess.ReadWrite,
                    FileShare.None))
                {
                    AssertTrue(
                        !log.ClearAll(),
                        "ClearAll must report failure when the active usage file cannot be moved.");
                }

                AssertTrue(
                    File.Exists(TrafficUsageLog.GetUsageFilePath()),
                    "A failed clear must leave the usage file in place.");
                AssertEqual(
                    originalLine,
                    File.ReadAllLines(TrafficUsageLog.GetUsageFilePath())[0],
                    "A failed clear must not modify the usage data.");
            }
            finally
            {
                log.Shutdown(TimeSpan.FromSeconds(5));
            }
        }

        private static void TestTrafficUsageDiagnosticsReportRescueState()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();

            string rescueLine = CreateRescueLine("adapter-diag", 10L, 5L, 5);
            WriteRescueFile(rescueLine);
            WriteRescueTransactionFile(1, BuildRescuePayload(rescueLine), -1L);

            TrafficUsageLog log = new TrafficUsageLog();
            try
            {
                TrafficUsageLogDiagnostics diagnostics = log.CreateDiagnostics();

                AssertEqual(1, diagnostics.OpenRescueFileCount, "The diagnostics must report the open rescue file.");
                AssertTrue(
                    diagnostics.MaintenanceBlockedByRescue,
                    "An open rescue transaction must be reported as a maintenance block.");
            }
            finally
            {
                log.Shutdown(TimeSpan.FromSeconds(5));
                CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
                CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            }
        }

        private static void TestMonitorSettingsSaveReportsFailureAndKeepsZeroTransparency()
        {
            CleanupFile(MonitorSettingsTestPaths.SettingsPath);
            CleanupFile(MonitorSettingsTestPaths.SettingsBackupPath);

            MonitorSettings settings = new MonitorSettings(
                "adapter-save",
                "Save Adapter",
                0D,
                transparencyPercent: 0);

            AssertTrue(settings.Save(), "Saving valid settings should succeed.");
            MonitorSettings reloaded = MonitorSettings.Load();
            AssertEqual(0, reloaded.TransparencyPercent, "Zero percent transparency must survive a save/load cycle.");

            MonitorSettings changed = settings.WithTransparencyPercent(20);
            using (new FileStream(
                MonitorSettings.GetCurrentSettingsPath(),
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                AssertTrue(
                    !changed.Save(),
                    "Saving must report failure when the settings file is locked.");
            }

            CleanupFile(MonitorSettingsTestPaths.SettingsPath);
            CleanupFile(MonitorSettingsTestPaths.SettingsBackupPath);
        }

        private static void TestTrafficUsageFormatterCsvSafety()
        {
            AssertEqual(
                "'=cmd",
                TrafficUsageFormatter.EscapeCsvValue("=cmd"),
                "Formula prefixes must be neutralized.");
            AssertEqual(
                "\"a;b\"",
                TrafficUsageFormatter.EscapeCsvValue("a;b"),
                "Separators must be quoted.");
            AssertEqual(
                "1.5 KB",
                TrafficUsageFormatter.FormatAmount(1536L, System.Globalization.CultureInfo.InvariantCulture),
                "Export amounts must use the invariant culture.");
            AssertEqual(
                "1,5 KB",
                TrafficUsageFormatter.FormatAmount(1536L, new System.Globalization.CultureInfo("de-DE")),
                "Display amounts must keep the current culture.");
        }

        private static void TestTrafficUsageExportTargetProtectionAndAtomicWrite()
        {
            CleanupFile(ExportPath);

            AssertTrue(
                TrafficUsageLog.IsInternalUsagePath(TrafficUsageLog.GetUsageFilePath()),
                "The active usage file must be protected from exports.");
            AssertTrue(
                TrafficUsageLog.IsInternalUsagePath(TrafficUsageLog.GetUsageArchiveFilePath()),
                "The usage archive must be protected from exports.");
            AssertTrue(
                TrafficUsageLog.IsInternalUsagePath(TrafficUsageLog.GetUsageRescueFilePath()),
                "The rescue file must be protected from exports.");
            AssertTrue(
                !TrafficUsageLog.IsInternalUsagePath(ExportPath),
                "A regular export path must not be blocked.");

            TrafficUsageLog.WriteLinesAtomically(ExportPath, new List<string>(new string[] { "erste", "zweite" }));
            AssertEqual(2, File.ReadAllLines(ExportPath).Length, "The atomic write must store all lines.");
            AssertEqual(
                0,
                Directory.GetFiles(BaseDirectory, Path.GetFileName(ExportPath) + ".tmp-*", SearchOption.TopDirectoryOnly).Length,
                "The atomic write must not leave temporary files behind.");

            TrafficUsageLog.WriteLinesAtomically(ExportPath, new List<string>(new string[] { "neu" }));
            AssertEqual("neu", File.ReadAllLines(ExportPath)[0], "The atomic write must replace existing content.");

            CleanupFile(ExportPath);
        }

        private static void TestMonitorSettingsClampsStoredPopupLocation()
        {
            MonitorSettings settings = new MonitorSettings(
                "adapter-clamp",
                "Clamp Adapter",
                0D,
                hasSavedPopupLocation: true,
                popupLocationX: 999999,
                popupLocationY: -999999);

            AssertEqual(32000, settings.PopupLocationX, "Stored popup coordinates must be clamped on construction.");
            AssertEqual(-32000, settings.PopupLocationY, "Stored popup coordinates must be clamped on construction.");
        }

        private static void TestDiagnosticsExportProtectsInternalFiles()
        {
            string zipPath = Path.Combine(BaseDirectory, "diagnose-test.zip");
            CleanupFile(zipPath);

            try
            {
                AssertTrue(
                    DiagnosticsExport.IsProtectedTargetPath(TrafficUsageLog.GetUsageFilePath()),
                    "The usage file must be a protected diagnostics target.");
                AssertTrue(
                    DiagnosticsExport.IsProtectedTargetPath(MonitorSettings.GetCurrentSettingsPath()),
                    "The settings file must be a protected diagnostics target.");
                AssertTrue(
                    !DiagnosticsExport.IsProtectedTargetPath(zipPath),
                    "A regular diagnostics path must not be blocked.");

                bool threw = false;
                try
                {
                    DiagnosticsExport.WriteZip(TrafficUsageLog.GetUsageFilePath(), "diagnose");
                }
                catch (InvalidOperationException)
                {
                    threw = true;
                }

                AssertTrue(threw, "Writing a diagnostics ZIP over the usage file must be refused.");

                DiagnosticsExport.WriteZip(zipPath, "diagnose");
                AssertTrue(File.Exists(zipPath), "A regular diagnostics ZIP must still be written.");
            }
            finally
            {
                CleanupFile(zipPath);
            }
        }

        private static void TestStoragePathContainment()
        {
            AssertTrue(
                AppStorage.IsPathWithinBaseDirectory(BaseDirectory),
                "The base directory itself must count as inside.");
            AssertTrue(
                AppStorage.IsPathWithinBaseDirectory(Path.Combine(BaseDirectory, "unterordner", "datei.txt")),
                "A file below the base directory must count as inside.");

            string root = Path.GetPathRoot(BaseDirectory);
            if (!string.IsNullOrWhiteSpace(root) &&
                !string.Equals(
                    root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase))
            {
                AssertTrue(
                    !AppStorage.IsPathWithinBaseDirectory(Path.Combine(root, "trafficview-ausserhalb.txt")),
                    "A path outside the base directory must not count as inside.");
            }
        }

        private static void TestDialogsAreNotTopMostAndAccessible()
        {
            using (TransparencyForm transparencyForm = new TransparencyForm(50, null))
            {
                AssertTrue(!transparencyForm.TopMost, "The transparency dialog must not be top most.");
                AssertTrue(
                    !string.IsNullOrWhiteSpace(transparencyForm.AccessibleName),
                    "The transparency dialog must expose an accessible name.");
                AssertEqual(System.Windows.Forms.AccessibleRole.Dialog, transparencyForm.AccessibleRole, "The transparency dialog must expose the dialog role.");
            }

            using (UsageSummaryForm usageForm = new UsageSummaryForm(
                new Func<UsageWindowData>(delegate
                {
                    return new UsageWindowData(
                        "Adapter",
                        new TrafficUsageSummary(),
                        new TrafficUsageSummary(),
                        new TrafficUsageSummary());
                }),
                new Func<bool>(delegate { return true; }),
                new Func<long, string>(delegate(long bytes) { return bytes.ToString(); }),
                new Func<string, bool>(delegate(string path) { return true; })))
            {
                AssertTrue(!usageForm.TopMost, "The usage window must not be top most.");
                AssertEqual(System.Windows.Forms.AccessibleRole.Dialog, usageForm.AccessibleRole, "The usage window must expose the dialog role.");
            }

            using (CalibrationForm calibrationForm = new CalibrationForm(new MonitorSettings(
                "adapter-dialog",
                "Dialog Adapter",
                0D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId), null))
            {
                AssertTrue(!calibrationForm.TopMost, "The calibration dialog must not be top most.");
                AssertEqual(System.Windows.Forms.AccessibleRole.Dialog, calibrationForm.AccessibleRole, "The calibration dialog must expose the dialog role.");
            }
        }

        private static void TestTrafficBaselinePolicyHandlesSourceAndAdapterChanges()
        {
            string reason;

            AssertTrue(
                TrafficSnapshotBaselinePolicy.ShouldResetBaseline(
                    1000L,
                    1000L,
                    2000L,
                    "adapter-id",
                    1100L,
                    1100L,
                    2200L,
                    "adapter-id",
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    NetworkSnapshot.CounterSourceIpv4Fallback,
                    out reason),
                "A counter source change must reset the baseline.");
            AssertEqual("counter-source-change", reason, "The reset reason must name the counter source change.");

            AssertTrue(
                TrafficSnapshotBaselinePolicy.ShouldResetBaseline(
                    1000L,
                    1000L,
                    2000L,
                    "adapter-id",
                    1100L,
                    1100L,
                    2200L,
                    "other-adapter-id",
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    out reason),
                "A stable adapter key change must reset the baseline.");
            AssertEqual("adapter-change", reason, "The reset reason must name the adapter change.");

            AssertTrue(
                !TrafficSnapshotBaselinePolicy.ShouldResetBaseline(
                    1000L,
                    1000L,
                    2000L,
                    "adapter-id",
                    1100L,
                    1100L,
                    2200L,
                    "adapter-id",
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    out reason),
                "An unchanged source and adapter must not reset the baseline.");

            AssertTrue(
                TrafficSnapshotBaselinePolicy.ShouldResetBaseline(
                    1000L,
                    1000L,
                    2000L,
                    "adapter-id",
                    900L,
                    1000L,
                    1900L,
                    "adapter-id",
                    NetworkSnapshot.CounterSourceNone,
                    NetworkSnapshot.CounterSourceNone,
                    out reason),
                "A counter reset must still reset the baseline.");
            AssertEqual("counter-reset", reason, "The reset reason must name the counter reset.");
        }

        private static void TestTrafficBaselinePolicyKeepsSameDisplayNameButDifferentId()
        {
            // Gleicher Anzeigename, andere stabile Kennung: muss als Adapterwechsel gelten.
            string reason;
            AssertTrue(
                TrafficSnapshotBaselinePolicy.ShouldResetBaseline(
                    1000L,
                    1000L,
                    2000L,
                    "id-old",
                    1000L,
                    1000L,
                    3000L,
                    "id-new",
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    NetworkSnapshot.CounterSourceInterfaceOctets,
                    out reason),
                "Reused display names must not hide an adapter change.");
            AssertEqual("adapter-change", reason, "The stable identifier decides the adapter change.");
        }

        private static void TestSkinPngHeaderValidation()
        {
            string pngPath = Path.Combine(BaseDirectory, "skin-header-test.png");
            string invalidPath = Path.Combine(BaseDirectory, "skin-header-test.bin");
            CleanupFile(pngPath);
            CleanupFile(invalidPath);

            try
            {
                using (Bitmap bitmap = new Bitmap(120, 40, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    bitmap.Save(pngPath, System.Drawing.Imaging.ImageFormat.Png);
                }

                int width;
                int height;
                AssertTrue(
                    PanelSkinCatalog.TryReadPngDimensions(pngPath, out width, out height),
                    "A valid PNG header must be readable.");
                AssertEqual(120, width, "The PNG header width must match the bitmap.");
                AssertEqual(40, height, "The PNG header height must match the bitmap.");

                File.WriteAllBytes(invalidPath, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12 });
                AssertTrue(
                    !PanelSkinCatalog.TryReadPngDimensions(invalidPath, out width, out height),
                    "A file without a PNG signature must be rejected before decoding.");
            }
            finally
            {
                CleanupFile(pngPath);
                CleanupFile(invalidPath);
            }
        }

        private static void TestOverlayMouseUpPolicy()
        {
            AssertEqual(
                OverlayMouseUpAction.ShowMenu,
                OverlayMouseUpPolicy.Resolve(true, true, false, false),
                "A simple left click must open the menu.");
            AssertEqual(
                OverlayMouseUpAction.CommitLocation,
                OverlayMouseUpPolicy.Resolve(true, true, true, false),
                "A completed left drag must commit the location even though left is also the menu button.");
            AssertEqual(
                OverlayMouseUpAction.None,
                OverlayMouseUpPolicy.Resolve(true, true, false, true),
                "A suppressed click must not open the menu.");
            AssertEqual(
                OverlayMouseUpAction.None,
                OverlayMouseUpPolicy.Resolve(true, false, false, false),
                "With swapped buttons a plain left click must not open the menu.");
            AssertEqual(
                OverlayMouseUpAction.CommitLocation,
                OverlayMouseUpPolicy.Resolve(true, false, true, false),
                "With swapped buttons a left drag must still commit the location.");
            AssertEqual(
                OverlayMouseUpAction.ShowMenu,
                OverlayMouseUpPolicy.Resolve(false, true, false, false),
                "With swapped buttons the right click must open the menu.");
            AssertEqual(
                OverlayMouseUpAction.None,
                OverlayMouseUpPolicy.Resolve(false, true, true, false),
                "A drag must never open the menu.");
        }

        private static void TestAppLogRotatesLargeLogFile()
        {
            string logPath = AppLog.GetCurrentLogPath();
            string logDirectory = Path.GetDirectoryName(logPath);
            Directory.CreateDirectory(logDirectory);
            CleanupFile(logPath);
            CleanupFile(logPath + ".1");
            CleanupFile(logPath + ".2");
            CleanupFile(logPath + ".3");
            CleanupFile(logPath + ".4");

            File.WriteAllText(logPath, new string('x', 300 * 1024));
            File.WriteAllText(logPath + ".1", "old-one");
            File.WriteAllText(logPath + ".2", "old-two");
            File.WriteAllText(logPath + ".3", "old-three");
            AppLog.Info("rotation smoke test");

            AssertTrue(File.Exists(logPath + ".1"), "Large log files should rotate to a .1 backup.");
            AssertTrue(File.Exists(logPath + ".2"), "Existing .1 log backup should rotate to .2.");
            AssertTrue(File.Exists(logPath + ".3"), "Existing .2 log backup should rotate to .3.");
            AssertTrue(!File.Exists(logPath + ".4"), "Log rotation should keep only the configured backup count.");
            AssertTrue(File.Exists(logPath), "A new current log file should be created after rotation.");
            AssertEqual("old-one", File.ReadAllText(logPath + ".2"), "The previous .1 backup should move to .2.");
            AssertEqual("old-two", File.ReadAllText(logPath + ".3"), "The previous .2 backup should move to .3.");

            FileInfo currentLog = new FileInfo(logPath);
            AssertTrue(currentLog.Length < 32 * 1024, "The current log file should only contain new entries after rotation.");
        }

        private static void TestDiagnosticsExportIncludesRotatedLogs()
        {
            string logPath = AppLog.GetCurrentLogPath();
            string diagnosticsZipPath = Path.Combine(BaseDirectory, "diagnostics-export.zip");
            CleanupFile(diagnosticsZipPath);
            CleanupFile(logPath);
            CleanupFile(logPath + ".1");
            CleanupFile(logPath + ".2");
            CleanupFile(logPath + ".3");

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            File.WriteAllText(logPath, "current-log");
            File.WriteAllText(logPath + ".1", "backup-one");
            File.WriteAllText(logPath + ".2", "backup-two");
            File.WriteAllText(logPath + ".3", "backup-three");

            DiagnosticsExport.WriteZip(diagnosticsZipPath, "diagnostics-body");

            using (ZipArchive archive = ZipFile.OpenRead(diagnosticsZipPath))
            {
                AssertTrue(archive.GetEntry("diagnostics.txt") != null, "Diagnostics ZIP should contain diagnostics text.");
                AssertTrue(archive.GetEntry("TrafficView.log") != null, "Diagnostics ZIP should contain the current log.");
                AssertTrue(archive.GetEntry("TrafficView.log.1") != null, "Diagnostics ZIP should contain the first rotated log.");
                AssertTrue(archive.GetEntry("TrafficView.log.2") != null, "Diagnostics ZIP should contain the second rotated log.");
                AssertTrue(archive.GetEntry("TrafficView.log.3") != null, "Diagnostics ZIP should contain the third rotated log.");
            }

            CleanupFile(diagnosticsZipPath);
        }

        private static void TestDiagnosticsExportSurvivesLockedLogFile()
        {
            string logPath = AppLog.GetCurrentLogPath();
            string diagnosticsZipPath = Path.Combine(BaseDirectory, "diagnostics-export-locked.zip");
            CleanupFile(diagnosticsZipPath);
            CleanupFile(logPath);

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            File.WriteAllText(logPath, "locked-log");

            using (FileStream lockedLog = new FileStream(logPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                DiagnosticsExport.WriteZip(diagnosticsZipPath, "diagnostics-body");
            }

            using (ZipArchive archive = ZipFile.OpenRead(diagnosticsZipPath))
            {
                AssertTrue(archive.GetEntry("diagnostics.txt") != null, "Diagnostics ZIP should still contain diagnostics text when a log is locked.");
                AssertTrue(archive.GetEntry("TrafficView.log") == null, "Diagnostics ZIP should not contain an empty entry for a locked log.");
                AssertTrue(archive.GetEntry("diagnostics-export-warnings.txt") != null, "Diagnostics ZIP should describe skipped locked logs.");
            }

            CleanupFile(diagnosticsZipPath);
        }

        private static void TestDiagnosticsExportManifest()
        {
            string diagnosticsZipPath = Path.Combine(BaseDirectory, "diagnostics-export-manifest.zip");

            try
            {
                CleanupFile(diagnosticsZipPath);
                DiagnosticsExport.WriteZip(diagnosticsZipPath, "manifest-test-body");

                using (ZipArchive archive = ZipFile.OpenRead(diagnosticsZipPath))
                {
                    ZipArchiveEntry manifestEntry = archive.GetEntry("diagnostics-manifest.txt");
                    AssertTrue(manifestEntry != null, "Diagnostics ZIP should contain diagnostics-manifest.txt.");
                    AssertTrue(manifestEntry.Name == "diagnostics-manifest.txt", "Manifest entry should have the correct name.");

                    ZipArchiveEntry diagnosticsEntry = archive.GetEntry("diagnostics.txt");
                    AssertTrue(diagnosticsEntry != null, "Diagnostics ZIP should contain diagnostics.txt.");

                    int entryIndex = 0;
                    int manifestIndex = -1;
                    int diagnosticsIndex = -1;
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        if (entry.Name == "diagnostics-manifest.txt") manifestIndex = entryIndex;
                        if (entry.Name == "diagnostics.txt") diagnosticsIndex = entryIndex;
                        entryIndex++;
                    }

                    AssertTrue(manifestIndex == entryIndex - 1, "diagnostics-manifest.txt should be the last ZIP entry.");
                    AssertTrue(diagnosticsIndex == 0, "diagnostics.txt should be the first ZIP entry.");

                    string manifestText;
                    using (StreamReader reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8))
                    {
                        manifestText = reader.ReadToEnd();
                    }

                    AssertTrue(
                        manifestText.IndexOf("TrafficView Diagnostics Export", StringComparison.Ordinal) >= 0,
                        "Manifest should contain the export header.");

                    AssertTrue(
                        manifestText.IndexOf("Created:") >= 0,
                        "Manifest should contain a creation timestamp.");

                    AssertTrue(
                        manifestText.IndexOf("diagnostics.txt") >= 0,
                        "Manifest should list known ZIP entries.");

                    AssertTrue(
                        manifestText.IndexOf("\\") < 0,
                        "Manifest must not contain absolute local paths (backslash).");
                }
            }
            finally
            {
                CleanupFile(diagnosticsZipPath);
            }
        }

        private static void TestStorageDiagnosticsReportsWritableSettingsPath()
        {
            string diagnostics = AppStorage.CreateStorageDiagnosticsText();
            AssertTrue(
                diagnostics.IndexOf("Settings path writable: yes", StringComparison.OrdinalIgnoreCase) >= 0,
                "Storage diagnostics should report the portable test settings path as writable.");
        }

        private static void TestRuntimeDiagnosticsReportsMemoryAndStartup()
        {
            RuntimeDiagnostics.MarkStartupCompleted();
            string diagnostics = RuntimeDiagnostics.CreateDiagnosticsText("Timers: smoke");

            AssertTrue(
                diagnostics.IndexOf("Startup ready:", StringComparison.OrdinalIgnoreCase) >= 0,
                "Runtime diagnostics should report startup readiness.");
            AssertTrue(
                diagnostics.IndexOf("Working set:", StringComparison.OrdinalIgnoreCase) >= 0,
                "Runtime diagnostics should report process memory.");
            AssertTrue(
                diagnostics.IndexOf("Timers: smoke", StringComparison.OrdinalIgnoreCase) >= 0,
                "Runtime diagnostics should include timer details.");
            AssertEqual("1.0 KB", RuntimeDiagnostics.FormatBytes(1024L), "Byte formatting should use binary units.");
        }

        private static void CreateTestSkin(string id, string directoryName)
        {
            string skinsDirectoryPath = Path.Combine(BaseDirectory, "Skins");
            string skinDirectoryPath = Path.Combine(skinsDirectoryPath, directoryName);
            Directory.CreateDirectory(skinDirectoryPath);

            File.WriteAllLines(
                Path.Combine(skinDirectoryPath, "skin.ini"),
                new[]
                {
                    "Id=" + id,
                    "DisplayNameFallback=" + directoryName,
                    "SurfaceEffect=none"
                });

            CreatePng(Path.Combine(skinDirectoryPath, "TrafficView.panel.90.png"), 92, 50);
            CreatePng(Path.Combine(skinDirectoryPath, "TrafficView.panel.png"), 102, 56);
            CreatePng(Path.Combine(skinDirectoryPath, "TrafficView.panel.110.png"), 112, 62);
            CreatePng(Path.Combine(skinDirectoryPath, "TrafficView.panel.125.png"), 128, 70);
            CreatePng(Path.Combine(skinDirectoryPath, "TrafficView.panel.150.png"), 153, 84);
        }

        private static void CreatePng(string path, int width, int height)
        {
            using (Bitmap bitmap = new Bitmap(width, height))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.FromArgb(12, 48, 12));
                }

                bitmap.Save(path, ImageFormat.Png);
            }
        }

        private static void TestTrafficUsageFlushesSingleRecordImmediately()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-flush-latency",
                "Flush Latency Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(log.QueueUsage(settings, 11L, 7L), "A single sample should be queued.");
            log.RequestFlush();

            AssertTrue(
                WaitForCondition(
                    delegate()
                    {
                        if (log.PendingRecordCount != 0)
                        {
                            return false;
                        }

                        try
                        {
                            return File.Exists(TrafficUsageLog.GetUsageFilePath()) &&
                                File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length == 1;
                        }
                        catch (IOException)
                        {
                            // Waehrend des Anhaengens ist die Datei kurz exklusiv offen.
                            return false;
                        }
                    },
                    2000),
                "A single record must reach the usage file within two seconds; a later hard process end then loses at most this one record.");

            AssertEqual(
                1,
                File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length,
                "The single flushed record should exist exactly once.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the immediate flush.");
        }

        private static void TestTrafficUsageRescueAppendsToUnfinishedGeneration()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-rescue-append",
                "Rescue Append Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string[] existingLines = new string[]
            {
                CreateRescueLine("adapter-rescue-append", 100L, 50L, 120),
                CreateRescueLine("adapter-rescue-append", 200L, 60L, 60)
            };

            // Rettungsdatei ohne Transaktionsdatei: sie wurde noch nie uebernommen.
            WriteRescueFile(existingLines);

            TrafficUsageLog log = new TrafficUsageLog();
            using (FileStream usageLock = new FileStream(
                TrafficUsageLog.GetUsageFilePath(),
                FileMode.Create,
                FileAccess.ReadWrite,
                FileShare.None))
            {
                for (int i = 0; i < 2; i++)
                {
                    AssertTrue(log.QueueUsage(settings, 10L, 5L), "Append-to-rescue sample should be queued.");
                }

                AssertTrue(log.Shutdown(TimeSpan.FromSeconds(2)), "Shutdown should preserve the new records in the rescue file.");
            }

            AssertEqual(
                1,
                TrafficUsageLog.EnumerateRescueFilePaths().Count,
                "An unfinished rescue file must be extended instead of creating another generation.");
            AssertEqual(
                4,
                File.ReadAllLines(TrafficUsageLog.GetUsageRescueFilePath()).Length,
                "The rescue file must contain the old and the new records.");
            AssertTrue(
                File.Exists(TrafficUsageLog.GetUsageRescueTransactionFilePath()),
                "A transaction file must describe the whole rescue file after appending.");

            TrafficUsageLog importLog = new TrafficUsageLog();
            importLog.RequestRescueImport();
            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 15000),
                "The extended rescue file should be imported and removed.");

            AssertEqual(
                4,
                File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length,
                "Every record of the extended rescue file must be imported exactly once.");
            TrafficUsageSummaries summaries = importLog.GetSummaries(settings);
            AssertEqual(320L, summaries.Daily.DownloadBytes, "Old and new rescued download bytes must be counted once.");
            AssertEqual(120L, summaries.Daily.UploadBytes, "Old and new rescued upload bytes must be counted once.");

            AssertTrue(importLog.Shutdown(TimeSpan.FromSeconds(5)), "Import log should shut down cleanly.");
        }

        private static void TestTrafficUsageCompressesArchiveWhileRescueTransactionIsOpen()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();

            MonitorSettings settings = new MonitorSettings(
                "adapter-blocked-compress",
                "Blocked Compress Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string oldArchiveLine = CreateRescueLine("adapter-blocked-compress", 1000L, 400L, 60 * 24 * 400);
            string activeLine = CreateRescueLine("adapter-blocked-compress", 10L, 5L, 1);

            File.WriteAllLines(TrafficUsageLog.GetUsageArchiveFilePath(), new[] { oldArchiveLine });
            File.WriteAllLines(TrafficUsageLog.GetUsageFilePath(), new[] { activeLine });

            // Offene Uebernahme: Rotation ist gesperrt, die Archivverdichtung nicht.
            WriteRescueTransactionFile(1, BuildRescuePayload(oldArchiveLine), 0L);

            TrafficUsageLog log = new TrafficUsageLog();
            TrafficUsageSummaries summaries = log.GetSummaries(settings);

            AssertEqual(0, log.RotationScanCount, "The active file must not be rotated while a rescue transaction is open.");
            AssertEqual(
                1,
                File.ReadAllLines(TrafficUsageLog.GetUsageFilePath()).Length,
                "The active file must stay unchanged while a rescue transaction is open.");
            AssertTrue(
                Directory.GetFiles(BaseDirectory, "Verbrauch.archiv.*.txt.gz").Length > 0,
                "The archive must be compressed even while a rescue transaction blocks the rotation.");

            List<string> archivedLines = new List<string>();
            foreach (string compressedPath in Directory.GetFiles(BaseDirectory, "Verbrauch.archiv.*.txt.gz"))
            {
                using (FileStream fileStream = new FileStream(compressedPath, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (GZipStream gzipStream = new GZipStream(fileStream, CompressionMode.Decompress))
                using (StreamReader reader = new StreamReader(gzipStream, Encoding.UTF8))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        archivedLines.Add(line);
                    }
                }
            }

            AssertTrue(archivedLines.Contains(oldArchiveLine), "The old record must survive in the compressed archive.");
            AssertEqual(15L, summaries.Daily.DownloadBytes + summaries.Daily.UploadBytes, "The active record must still be counted.");

            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupCompressedUsageArchives();
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageFilePath());

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the blocked-compression test.");
        }

        private static void TestTrafficUsageDiagnosticsReportsRescueBytes()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            string rescueLine = CreateRescueLine("adapter-diag-bytes", 4L, 2L, 5);
            WriteRescueFile(rescueLine);
            WriteRescueTransactionFile(1, BuildRescuePayload(rescueLine), -1L);

            TrafficUsageLog log = new TrafficUsageLog();
            TrafficUsageLogDiagnostics diagnostics = log.CreateDiagnostics();

            AssertEqual(1, diagnostics.OpenRescueFileCount, "One open rescue file should be reported.");
            AssertTrue(diagnostics.OpenRescueFileBytes > 0L, "The rescue file size should be reported.");
            AssertTrue(!diagnostics.RescueStorageWarning, "A single small rescue file must not raise the storage warning.");
            AssertTrue(diagnostics.MaintenanceBlockedByRescue, "An open rescue transaction must be reported as a maintenance block.");

            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
        }

        private static void TestTrafficUsageRescuesWhenUsagePathIsNotAFile()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            string usagePath = TrafficUsageLog.GetUsageFilePath();
            if (Directory.Exists(usagePath))
            {
                Directory.Delete(usagePath, true);
            }

            MonitorSettings settings = new MonitorSettings(
                "adapter-path-collision",
                "Path Collision Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            // Ein Verzeichnis am Dateipfad simuliert einen Dateisystemfehler, ohne Rechte
            // am System zu veraendern.
            Directory.CreateDirectory(usagePath);

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(log.QueueUsage(settings, 30L, 12L), "A sample for the blocked path should be queued.");
            AssertTrue(
                log.Shutdown(TimeSpan.FromSeconds(2)),
                "Shutdown must preserve the pending sample instead of reporting success silently.");
            AssertEqual(1, CountRescueLines(), "The blocked sample must be rescued.");

            Directory.Delete(usagePath, true);

            TrafficUsageLog importLog = new TrafficUsageLog();
            importLog.RequestRescueImport();
            AssertTrue(
                WaitForFileRemoved(TrafficUsageLog.GetUsageRescueFilePath(), 20000),
                "The rescued sample should be imported once the usage path is usable again.");

            AssertEqual(1, File.ReadAllLines(usagePath).Length, "The rescued sample must be stored exactly once.");
            TrafficUsageSummaries summaries = importLog.GetSummaries(settings);
            AssertEqual(30L, summaries.Daily.DownloadBytes, "The rescued download bytes must be counted.");
            AssertEqual(12L, summaries.Daily.UploadBytes, "The rescued upload bytes must be counted.");

            AssertTrue(importLog.Shutdown(TimeSpan.FromSeconds(5)), "Import log should shut down cleanly.");
        }

        private static void TestTrafficUsageRecoversFromTruncatedMultibyteTail()
        {
            CleanupFile(TrafficUsageLog.GetUsageFilePath());
            CleanupFile(TrafficUsageLog.GetUsageArchiveFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueFilePath());
            CleanupFile(TrafficUsageLog.GetUsageRescueTransactionFilePath());

            MonitorSettings settings = new MonitorSettings(
                "adapter-truncated-tail",
                "Truncated Tail Adapter",
                900D,
                panelSkinId: PanelSkinCatalog.DefaultSkinId);

            string intactLine = CreateRescueLine("adapter-truncated-tail", 100L, 40L, 10);
            byte[] prefix = Encoding.UTF8.GetBytes(intactLine + "\r\n");
            byte[] truncatedCharacter = new byte[] { 0xE2, 0x82 };

            using (FileStream stream = new FileStream(TrafficUsageLog.GetUsageFilePath(), FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(prefix, 0, prefix.Length);
                stream.Write(truncatedCharacter, 0, truncatedCharacter.Length);
            }

            TrafficUsageLog log = new TrafficUsageLog();
            AssertTrue(log.QueueUsage(settings, 7L, 3L), "A sample after a truncated byte sequence should be queued.");
            AssertTrue(log.FlushPending(), "A sample after a truncated byte sequence should flush successfully.");

            TrafficUsageSummaries summaries = log.GetSummaries(settings);
            AssertEqual(107L, summaries.Daily.DownloadBytes, "The intact record and the new record must be counted exactly.");
            AssertEqual(43L, summaries.Daily.UploadBytes, "The intact record and the new record must be counted exactly.");

            AssertTrue(log.Shutdown(TimeSpan.FromSeconds(5)), "Shutdown should succeed after the truncated-tail test.");
            AssertTrue(log.ClearAll(), "Usage data with a truncated tail should be clearable.");
        }

        private static void TestPathIdentityComparesAndContains()
        {
            string basePath = Path.Combine(BaseDirectory, "PathIdentityBase");

            AssertTrue(
                PathIdentity.AreSame(basePath, basePath + Path.DirectorySeparatorChar),
                "Ein abschliessendes Verzeichnistrennzeichen darf zwei Pfade nicht unterscheiden.");
            AssertTrue(
                PathIdentity.AreSame(basePath.ToUpperInvariant(), basePath.ToLowerInvariant()),
                "Pfadvergleiche muessen unabhaengig von der Gross-/Kleinschreibung sein.");
            AssertTrue(
                PathIdentity.AreSame(Path.Combine(basePath, "a", "..", "b"), Path.Combine(basePath, "b")),
                "Relative Bestandteile muessen normalisiert werden.");

            AssertTrue(
                PathIdentity.IsWithin(Path.Combine(basePath, "child", "file.txt"), basePath),
                "Ein Kindpfad muss innerhalb des Basisordners liegen.");
            AssertTrue(
                PathIdentity.IsWithin(basePath, basePath),
                "Der Basisordner selbst gilt als enthalten.");
            AssertTrue(
                !PathIdentity.IsWithin(basePath + "x", basePath),
                "Ein Ordner mit gleichem Praefix darf nicht als enthalten gelten.");
            AssertTrue(
                !PathIdentity.IsWithin(Path.Combine(basePath, "..", "outside.txt"), basePath),
                "Ein Pfad ueber '..' darf nicht als enthalten gelten.");
        }

        private static void TestAtomicFileWritesAndReplaces()
        {
            string directoryPath = Path.Combine(BaseDirectory, "AtomicFile");
            CleanupDirectory(directoryPath);
            Directory.CreateDirectory(directoryPath);

            string targetPath = Path.Combine(directoryPath, "settings.ini");
            AtomicFile.WriteAllLinesAtomic(targetPath, new[] { "first=1", "second=2" }, false, false, "Testdatei");

            byte[] firstBytes = File.ReadAllBytes(targetPath);
            AssertTrue(
                firstBytes.Length > 0 && firstBytes[0] != 0xEF,
                "Ohne BOM-Option darf die Datei nicht mit einem UTF-8-BOM beginnen.");
            AssertEqual(2, File.ReadAllLines(targetPath).Length, "Die erste Fassung muss beide Zeilen enthalten.");

            AtomicFile.WriteAllLinesAtomic(targetPath, new[] { "third=3" }, true, false, "Testdatei");
            byte[] secondBytes = File.ReadAllBytes(targetPath);
            AssertTrue(
                secondBytes.Length >= 3 && secondBytes[0] == 0xEF && secondBytes[1] == 0xBB && secondBytes[2] == 0xBF,
                "Mit BOM-Option muss die Datei mit dem UTF-8-BOM beginnen.");
            AssertEqual("third=3", File.ReadAllLines(targetPath)[0], "Die zweite Fassung muss die erste ersetzen.");

            string[] leftovers = Directory.GetFiles(directoryPath, "*.tmp");
            AssertEqual(0, leftovers.Length, "Nach dem Ersetzen duerfen keine Temp-Dateien uebrig bleiben.");

            AssertTrue(AtomicFile.TryDelete(targetPath, "Testdatei"), "TryDelete muss die Datei entfernen.");
            AssertTrue(!File.Exists(targetPath), "TryDelete muss die Datei wirklich entfernen.");

            CleanupDirectory(directoryPath);
        }

        private static void CleanupFile(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }

        private static void CleanupDirectory(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path))
            {
                Directory.Delete(path, true);
            }
        }

        private static void CleanupCompressedUsageArchives()
        {
            if (!Directory.Exists(BaseDirectory))
            {
                return;
            }

            foreach (string path in Directory.GetFiles(BaseDirectory, "Verbrauch.archiv.*.txt.gz", SearchOption.TopDirectoryOnly))
            {
                File.Delete(path);
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string message)
        {
            if (!object.Equals(expected, actual))
            {
                throw new InvalidOperationException(
                    string.Format("{0} Expected='{1}' Actual='{2}'", message, expected, actual));
            }
        }

        private static class MonitorSettingsTestPaths
        {
            public static readonly string SettingsPath = Path.Combine(BaseDirectory, "TrafficView.settings.ini");
            public static readonly string SettingsBackupPath = Path.Combine(BaseDirectory, "TrafficView.settings.ini_");
        }
    }
}







