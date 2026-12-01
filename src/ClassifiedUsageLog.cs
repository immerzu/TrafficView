using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace TrafficView
{
    internal sealed class ClassifiedUsageSummary
    {
        public long IntranetDownloadBytes;
        public long IntranetUploadBytes;
        public long InternetDownloadBytes;
        public long InternetUploadBytes;
        public bool HasMeasurement;

        public long ClassifiedTotalBytes
        {
            get
            {
                return this.IntranetDownloadBytes + this.IntranetUploadBytes +
                    this.InternetDownloadBytes + this.InternetUploadBytes;
            }
        }

        public bool HasData
        {
            get { return this.HasMeasurement || this.ClassifiedTotalBytes > 0; }
        }
    }

    internal sealed class ClassifiedUsageSnapshot
    {
        public readonly ClassifiedUsageSummaries Summaries = new ClassifiedUsageSummaries();
        public readonly Dictionary<DateTime, long[]> Days = new Dictionary<DateTime, long[]>();
        public DateTime EvaluatedAtLocal;
    }

    internal sealed class ClassifiedUsageSummaries
    {
        public ClassifiedUsageSummary Daily = new ClassifiedUsageSummary();
        public ClassifiedUsageSummary Weekly = new ClassifiedUsageSummary();
        public ClassifiedUsageSummary Monthly = new ClassifiedUsageSummary();
        public bool IsIncomplete;
        public bool HasData;
    }

    /// <summary>
    /// Getrennte Verbrauchsdatei fuer die klassifizierte Messung.
    /// Format: TimestampUtc|AdapterKey|IntranetDown|IntranetUp|InternetDown|InternetUp
    /// Die bestehende Verbrauch.txt bleibt unveraendert.
    /// </summary>
    internal sealed class ClassifiedUsageLog : IDisposable
    {
        internal const string FileName = "Verbrauch_Klassifiziert.txt";
        internal const string ArchiveFileName = "Verbrauch_Klassifiziert.archiv.txt";
        private const long RotationBytes = 256L * 1024L;

        private readonly object sync = new object();
        private readonly List<string> pending = new List<string>();
        private readonly Timer flushTimer;
        private bool disposed;
        internal bool HasWriteError { get; private set; }

        internal ClassifiedUsageLog()
        {
            this.flushTimer = new Timer(FlushTimerCallback, null, 2000, 2000);
        }

        internal static string GetFilePath()
        {
            return Path.Combine(AppStorage.GetSettingsDirectoryPath(), FileName);
        }

        internal static string GetArchiveFilePath()
        {
            return Path.Combine(AppStorage.GetSettingsDirectoryPath(), ArchiveFileName);
        }

        internal void QueueUsage(string adapterKey, long intranetDownload, long intranetUpload, long internetDownload, long internetUpload)
        {
            this.QueueUsageAt(DateTime.UtcNow, adapterKey, intranetDownload, intranetUpload, internetDownload, internetUpload);
        }

        internal void QueueUsageAt(DateTime timestampUtc, string adapterKey, long intranetDownload, long intranetUpload, long internetDownload, long internetUpload)
        {

            string key = (adapterKey ?? string.Empty).Replace('|', '_');
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}|{4}|{5}",
                timestampUtc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture),
                key,
                Math.Max(0L, intranetDownload),
                Math.Max(0L, intranetUpload),
                Math.Max(0L, internetDownload),
                Math.Max(0L, internetUpload));

            lock (this.sync)
            {
                this.pending.Add(line);
            }
        }

        internal void RequestFlush()
        {
            ThreadPool.QueueUserWorkItem(delegate { this.Flush(); });
        }

        internal void Flush()
        {
            lock (this.sync)
            {
                if (this.pending.Count == 0)
                {
                    return;
                }

                try
                {
                    this.RotateIfNeeded();
                    string path = GetFilePath();
                    List<string> lines = File.Exists(path) ? new List<string>(File.ReadAllLines(path)) : new List<string>();
                    lines.AddRange(this.pending);
                    WriteLinesAtomic(path, lines);
                    this.pending.Clear();
                    this.HasWriteError = false;
                }
                catch (Exception ex)
                {
                    this.HasWriteError = true;
                    AppLog.WarnOnce("classified-usage-write", "Internetverbrauch konnte nicht gespeichert werden: " + ex.Message);
                }
            }
        }

        internal void Shutdown()
        {
            this.Flush();
            lock (this.sync)
            {
                // Ein fehlgeschlagener atomarer Schreibvorgang hat keine Zeile
                // uebernommen. Unveroeffentlichte Zeilen separat erhalten.
                if (this.pending.Count > 0)
                {
                    try
                    {
                        WriteLinesAtomic(NewArchivePath(), this.pending);
                        this.pending.Clear();
                    }
                    catch (Exception ex)
                    {
                        AppLog.WarnOnce("classified-usage-rescue", "Internetverbrauch bleibt ungespeichert: " + ex.Message);
                    }
                }
            }
            try
            {
                this.flushTimer.Dispose();
            }
            catch (Exception)
            {
            }
        }

        private void FlushTimerCallback(object state)
        {
            if (this.disposed)
            {
                return;
            }

            this.Flush();
        }

        private void RotateIfNeeded()
        {
            string path = GetFilePath();
            if (!File.Exists(path))
            {
                return;
            }

            FileInfo info = new FileInfo(path);
            if (info.Length < RotationBytes)
            {
                return;
            }

            // Ein einziges Umbenennen statt Copy/Truncate: auch bei Abbruch
            // erscheint jede gespeicherte Zeile in genau einer Datei.
            File.Move(path, NewArchivePath());
        }

        private static string NewArchivePath()
        {
            return Path.Combine(AppStorage.GetSettingsDirectoryPath(), "Verbrauch_Klassifiziert.archiv." + Guid.NewGuid().ToString("N") + ".txt");
        }

        internal static bool IsInternalPath(string path)
        {
            string directory = Path.GetDirectoryName(Path.GetFullPath(path));
            return string.Equals(directory, Path.GetFullPath(AppStorage.GetSettingsDirectoryPath()).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileName(path).StartsWith("Verbrauch_Klassifiziert", StringComparison.OrdinalIgnoreCase);
        }

        private static string[] GetDataPaths()
        {
            List<string> paths = new List<string>();
            paths.Add(GetFilePath());
            paths.Add(GetArchiveFilePath());
            string directory = AppStorage.GetSettingsDirectoryPath();
            if (Directory.Exists(directory)) paths.AddRange(Directory.GetFiles(directory, "Verbrauch_Klassifiziert.archiv.*.txt"));
            return paths.ToArray();
        }

        private static void WriteLinesAtomic(string path, IEnumerable<string> lines)
        {
            AtomicFile.EnsureParentDirectory(path);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (FileStream stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    foreach (string line in lines) writer.WriteLine(line);
                    writer.Flush();
                    stream.Flush(true);
                }
                AtomicFile.ReplaceFile(temporary, path, false);
            }
            finally
            {
                AtomicFile.DeleteQuiet(temporary);
            }
        }

        internal bool ClearAll()
        {
            this.Flush();
            try
            {
                string[] paths = GetDataPaths();
                foreach (string path in paths)
                {
                    if (File.Exists(path))
                    {
                        string backup = path + ".delete-" + Guid.NewGuid().ToString("N");
                        File.Move(path, backup);
                    }
                }

                return true;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("classified-usage-clear", "Klassifizierter Verbrauch konnte nicht geleert werden: " + ex.Message);
                return false;
            }
        }

        internal Dictionary<DateTime, long[]> GetDailyTotals(string adapterKey, DateTime monthStartLocal)
        {
            return this.GetMonthSnapshot(adapterKey, UsagePeriodMath.GetMonthStart(monthStartLocal).AddMonths(1).AddTicks(-1)).Days;
        }

        internal ClassifiedUsageSummaries GetSummaries(string adapterKey)
        {
            return this.GetMonthSnapshot(adapterKey, DateTime.Now).Summaries;
        }

        internal ClassifiedUsageSnapshot GetMonthSnapshot(string adapterKey, DateTime nowLocal)
        {
            lock (this.sync)
            {
                this.Flush();
                ClassifiedUsageSnapshot result = new ClassifiedUsageSnapshot();
                result.EvaluatedAtLocal = nowLocal;
                result.Summaries.IsIncomplete = this.HasWriteError;
                DateTime monthStart = UsagePeriodMath.GetMonthStart(nowLocal);
                DateTime weekStart = MathHelpers.GetStartOfWeek(nowLocal);
                if (weekStart < monthStart) weekStart = monthStart;
                try
                {
                    foreach (string path in GetDataPaths())
                    {
                        if (File.Exists(path))
                        {
                            foreach (string line in File.ReadLines(path)) ReadLine(line, adapterKey, monthStart, nowLocal, result);
                        }
                    }
                }
                catch (Exception ex)
                {
                    result.Summaries.IsIncomplete = true;
                    AppLog.WarnOnce("classified-usage-read", "Internetverbrauch konnte nicht vollstaendig gelesen werden: " + ex.Message);
                }

                // Auch bei einem gesperrten Datentraeger gemessene Werte anzeigen.
                foreach (string line in this.pending) ReadLine(line, adapterKey, monthStart, nowLocal, result);
                foreach (KeyValuePair<DateTime, long[]> day in result.Days)
                {
                    Accumulate(result.Summaries.Monthly, day.Value);
                    if (day.Key >= weekStart) Accumulate(result.Summaries.Weekly, day.Value);
                    if (day.Key == nowLocal.Date) Accumulate(result.Summaries.Daily, day.Value);
                }
                result.Summaries.HasData = result.Summaries.Monthly.HasData;
                return result;
            }
        }

        private static void ReadLine(string line, string adapterKey, DateTime monthStart, DateTime nowLocal, ClassifiedUsageSnapshot result)
        {
            string[] parts = line.Split('|');
            if (parts.Length != 6) { result.Summaries.IsIncomplete = true; return; }
            if (!string.IsNullOrEmpty(adapterKey) && !string.Equals(parts[1], adapterKey, StringComparison.OrdinalIgnoreCase)) return;
            DateTime timestamp;
            if (!DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp) || timestamp.Kind == DateTimeKind.Unspecified)
            {
                result.Summaries.IsIncomplete = true;
                return;
            }
            DateTime local = timestamp.ToLocalTime();
            if (local < monthStart || local > nowLocal) return;
            long[] parsed = new long[4];
            for (int i = 0; i < 4; i++)
            {
                if (!long.TryParse(parts[i + 2], NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed[i]) || parsed[i] < 0)
                {
                    result.Summaries.IsIncomplete = true;
                    return;
                }
            }
            long[] values;
            if (!result.Days.TryGetValue(local.Date, out values))
            {
                values = new long[4];
                result.Days[local.Date] = values;
            }
            for (int i = 0; i < 4; i++) values[i] = MathHelpers.SafeAdd(values[i], parsed[i]);
        }

        private static void Accumulate(ClassifiedUsageSummary summary, long[] values)
        {
            summary.HasMeasurement = true;
            summary.IntranetDownloadBytes = MathHelpers.SafeAdd(summary.IntranetDownloadBytes, values[0]);
            summary.IntranetUploadBytes = MathHelpers.SafeAdd(summary.IntranetUploadBytes, values[1]);
            summary.InternetDownloadBytes = MathHelpers.SafeAdd(summary.InternetDownloadBytes, values[2]);
            summary.InternetUploadBytes = MathHelpers.SafeAdd(summary.InternetUploadBytes, values[3]);
        }

        public void Dispose()
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            this.Shutdown();
        }
    }
}



