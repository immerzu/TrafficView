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
            get { return this.ClassifiedTotalBytes > 0; }
        }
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
        private const long RotationBytes = 2L * 1024L * 1024L;

        private readonly object sync = new object();
        private readonly List<string> pending = new List<string>();
        private readonly Timer flushTimer;
        private bool disposed;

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
            long total = intranetDownload + intranetUpload + internetDownload + internetUpload;
            if (total <= 0)
            {
                return;
            }

            string key = (adapterKey ?? string.Empty).Replace('|', '_');
            string line = string.Format(
                CultureInfo.InvariantCulture,
                "{0}|{1}|{2}|{3}|{4}|{5}",
                DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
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
            List<string> lines;
            lock (this.sync)
            {
                if (this.pending.Count == 0)
                {
                    return;
                }

                lines = new List<string>(this.pending);
                this.pending.Clear();
            }

            try
            {
                this.RotateIfNeeded();
                AppendLines(GetFilePath(), lines);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("classified-usage-write", "Klassifizierter Verbrauch konnte nicht gespeichert werden: " + ex.Message);
                lock (this.sync)
                {
                    this.pending.InsertRange(0, lines);
                    if (this.pending.Count > 4096)
                    {
                        this.pending.RemoveRange(0, this.pending.Count - 4096);
                    }
                }
            }
        }

        internal void Shutdown()
        {
            this.Flush();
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

            string archivePath = GetArchiveFilePath();
            foreach (string line in File.ReadAllLines(path))
            {
                if (!string.IsNullOrWhiteSpace(line))
                {
                    AppendLines(archivePath, new string[] { line });
                }
            }

            File.WriteAllText(path, string.Empty, new UTF8Encoding(false));
        }

        private static void AppendLines(string path, IEnumerable<string> lines)
        {
            AtomicFile.EnsureParentDirectory(path);
            using (FileStream stream = new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read))
            using (StreamWriter writer = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                foreach (string line in lines)
                {
                    writer.WriteLine(line);
                }

                writer.Flush();
                stream.Flush(true);
            }
        }

        internal bool ClearAll()
        {
            this.Flush();
            try
            {
                string[] paths = new string[] { GetFilePath(), GetArchiveFilePath() };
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
            this.Flush();
            Dictionary<DateTime, long[]> result = new Dictionary<DateTime, long[]>();
            ReadDailyTotalsFromFile(GetArchiveFilePath(), adapterKey, monthStartLocal, result);
            ReadDailyTotalsFromFile(GetFilePath(), adapterKey, monthStartLocal, result);
            return result;
        }

        private static void ReadDailyTotalsFromFile(
            string path,
            string adapterKey,
            DateTime monthStartLocal,
            Dictionary<DateTime, long[]> result)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] parts = line.Split('|');
                    if (parts.Length != 6)
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(adapterKey) &&
                        !string.Equals(parts[1], adapterKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    DateTime timestamp;
                    if (!DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp))
                    {
                        continue;
                    }

                    DateTime local = timestamp.ToLocalTime();
                    if (local.Year != monthStartLocal.Year || local.Month != monthStartLocal.Month)
                    {
                        continue;
                    }

                    DateTime date = local.Date;
                    long[] values;
                    if (!result.TryGetValue(date, out values))
                    {
                        values = new long[4];
                        result[date] = values;
                    }

                    values[0] = MathHelpers.SafeAdd(values[0], ParseLong(parts[2]));
                    values[1] = MathHelpers.SafeAdd(values[1], ParseLong(parts[3]));
                    values[2] = MathHelpers.SafeAdd(values[2], ParseLong(parts[4]));
                    values[3] = MathHelpers.SafeAdd(values[3], ParseLong(parts[5]));
                }
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce("classified-usage-daily-read", "Klassifizierte Tageswerte konnten nicht gelesen werden: " + ex.Message);
            }
        }
        internal ClassifiedUsageSummaries GetSummaries(string adapterKey)
        {
            this.Flush();

            ClassifiedUsageSummaries result = new ClassifiedUsageSummaries();
            DateTime nowLocal = DateTime.Now;
            DateTime today = nowLocal.Date;
            DateTime weekStart = MathHelpers.GetStartOfWeek(nowLocal);

            ReadInto(GetArchiveFilePath(), adapterKey, today, weekStart, nowLocal, result);
            ReadInto(GetFilePath(), adapterKey, today, weekStart, nowLocal, result);

            result.HasData = result.Daily.HasData || result.Weekly.HasData || result.Monthly.HasData;
            return result;
        }

        private static void ReadInto(
            string path,
            string adapterKey,
            DateTime today,
            DateTime weekStart,
            DateTime nowLocal,
            ClassifiedUsageSummaries result)
        {
            if (!File.Exists(path))
            {
                return;
            }

            try
            {
                foreach (string line in File.ReadAllLines(path))
                {
                    string[] parts = line.Split('|');
                    if (parts.Length != 6)
                    {
                        continue;
                    }

                    string key = parts[1];
                    if (!string.IsNullOrEmpty(adapterKey) &&
                        !string.Equals(key, adapterKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    DateTime timestamp;
                    if (!DateTime.TryParse(parts[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out timestamp))
                    {
                        continue;
                    }

                    long intranetDownload = ParseLong(parts[2]);
                    long intranetUpload = ParseLong(parts[3]);
                    long internetDownload = ParseLong(parts[4]);
                    long internetUpload = ParseLong(parts[5]);

                    DateTime local = timestamp.ToLocalTime();
                    if (local.Year == nowLocal.Year && local.Month == nowLocal.Month)
                    {
                        Accumulate(result.Monthly, local, nowLocal, intranetDownload, intranetUpload, internetDownload, internetUpload);
                    }

                    if (local.Date == today)
                    {
                        Accumulate(result.Daily, local, nowLocal, intranetDownload, intranetUpload, internetDownload, internetUpload);
                    }

                    if (MathHelpers.GetStartOfWeek(local) == weekStart)
                    {
                        Accumulate(result.Weekly, local, nowLocal, intranetDownload, intranetUpload, internetDownload, internetUpload);
                    }
                }
            }
            catch (Exception ex)
            {
                result.IsIncomplete = true;
                AppLog.WarnOnce("classified-usage-read", "Klassifizierter Verbrauch konnte nicht gelesen werden: " + ex.Message);
            }
        }

        private static void Accumulate(
            ClassifiedUsageSummary summary,
            DateTime local,
            DateTime nowLocal,
            long intranetDownload,
            long intranetUpload,
            long internetDownload,
            long internetUpload)
        {
            summary.IntranetDownloadBytes = MathHelpers.SafeAdd(summary.IntranetDownloadBytes, intranetDownload);
            summary.IntranetUploadBytes = MathHelpers.SafeAdd(summary.IntranetUploadBytes, intranetUpload);
            summary.InternetDownloadBytes = MathHelpers.SafeAdd(summary.InternetDownloadBytes, internetDownload);
            summary.InternetUploadBytes = MathHelpers.SafeAdd(summary.InternetUploadBytes, internetUpload);
        }

        private static long ParseLong(string value)
        {
            long parsed;
            if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                return Math.Max(0L, parsed);
            }

            return 0L;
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



