using System;
using System.Collections.Generic;
using System.IO;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private UsageWindowData CreateUsageWindowData()
        {
            DateTime now = DateTime.Now;
            DateTime monthStart = UsagePeriodMath.GetMonthStart(now);
            DateTime monthEnd = UsagePeriodMath.GetMonthEnd(now);
            // Physischer Internetverbrauch gehoert zur Verbindung insgesamt,
            // unabhaengig vom fuer die Live-Geschwindigkeit ausgewaehlten Adapter.
            ClassifiedUsageSnapshot snapshot = this.classifiedUsageLog != null
                ? this.classifiedUsageLog.GetMonthSnapshot(null, now)
                : new ClassifiedUsageSnapshot();
            List<UsageDaySample> days = new List<UsageDaySample>();
            for (int day = 1; day <= monthEnd.Day; day++)
            {
                UsageDaySample sample = new UsageDaySample();
                sample.Date = monthStart.AddDays(day - 1);
                sample.IsFuture = sample.Date > now.Date;
                long[] values;
                if (snapshot.Days.TryGetValue(sample.Date, out values))
                {
                    sample.InternetDownloadBytes = values[2];
                    sample.InternetUploadBytes = values[3];
                    sample.HasClassifiedData = true;
                }
                days.Add(sample);
            }
            string status = this.GetInternetCaptureStatus();
            if (this.classifiedUsageLog != null && this.classifiedUsageLog.HasWriteError)
                status += " " + UiLanguage.Get("UsageWindow.WriteFailed", "Speichern unterbrochen; gemessene Werte sind noch im Arbeitsspeicher.");
            return new UsageWindowData(
                UiLanguage.Get("UsageWindow.AllConnections", "Alle physischen Internetverbindungen"),
                null, null, null, snapshot.Summaries.IsIncomplete, snapshot.Summaries,
                days, monthStart, monthEnd, status, now);
        }

        private bool ClearUsageData()
        {
            bool cleared = this.trafficUsageLog.ClearAll();
            if (this.classifiedUsageLog != null && !this.classifiedUsageLog.ClearAll())
            {
                cleared = false;
            }

            return cleared;
        }

        private bool ExportUsageData(string targetPath)
        {
            if (string.IsNullOrWhiteSpace(targetPath))
            {
                return false;
            }

            try
            {
                UsageWindowData usageWindowData = this.CreateUsageWindowData();
                List<string> csvLines = new List<string>();
                csvLines.Add("Internetverbrauch;" + usageWindowData.PeriodStartLocal.ToString("yyyy-MM-dd") + ";" + usageWindowData.PeriodEndLocal.ToString("yyyy-MM-dd"));
                csvLines.Add("Auswertung;" + usageWindowData.EvaluatedAtLocal.ToString("o"));
                csvLines.Add("Status;" + TrafficUsageFormatter.EscapeCsvValue(usageWindowData.CaptureStatus));
                csvLines.Add("Internetverbrauch (B);Heute;Woche;Monat");
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowUpload", "Upload", usageWindowData.Classified, 3));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowDownload", "Download", usageWindowData.Classified, 4));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.SummaryTotal", "Gesamtverbrauch", usageWindowData.Classified, 5));
                csvLines.Add(string.Empty);
                csvLines.Add("Datum;Upload (B);Download (B);Gesamt (B)");
                foreach (UsageDaySample day in usageWindowData.Days)
                {
                    csvLines.Add(day.Date.ToString("yyyy-MM-dd") + ";" + InternetCsvValues(day.HasClassifiedData && !day.IsFuture, day.InternetUploadBytes, day.InternetDownloadBytes));
                }
                csvLines.Add(string.Empty);
                csvLines.Add("Wochenbeginn;Wochenende;Upload (B);Download (B);Gesamt (B)");
                foreach (UsageDateRange range in UsagePeriodMath.GetWeekRanges(usageWindowData.PeriodStartLocal, usageWindowData.PeriodEndLocal))
                {
                    bool measured = false;
                    long upload = 0L, download = 0L;
                    foreach (UsageDaySample day in usageWindowData.Days)
                    {
                        if (day.Date < range.Start || day.Date > range.End || day.IsFuture) continue;
                        measured |= day.HasClassifiedData;
                        upload = MathHelpers.SafeAdd(upload, day.InternetUploadBytes);
                        download = MathHelpers.SafeAdd(download, day.InternetDownloadBytes);
                    }
                    csvLines.Add(range.Start.ToString("yyyy-MM-dd") + ";" + range.End.ToString("yyyy-MM-dd") + ";" + InternetCsvValues(measured, upload, download));
                }
                if (TrafficUsageLog.IsInternalUsagePath(targetPath) || ClassifiedUsageLog.IsInternalPath(targetPath))
                {
                    AppLog.WarnOnce("traffic-usage-window-export-target-conflicts-with-usage-storage", "CSV-Ziel kollidiert mit einer internen Verbrauchsdatei.");
                    return false;
                }

                TrafficUsageLog.WriteLinesAtomically(targetPath, csvLines);

                return true;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "traffic-usage-window-export-failed",
                    string.Format("Verbrauchsdaten konnten nicht nach '{0}' exportiert werden.", targetPath),
                    ex);
                return false;
            }
        }


        private static string BuildClassifiedCsvLine(string languageKey, string fallback, ClassifiedUsageSummaries classified, int field)
        {
            ClassifiedUsageSummary[] periods = classified == null
                ? new ClassifiedUsageSummary[] { null, null, null }
                : new ClassifiedUsageSummary[] { classified.Daily, classified.Weekly, classified.Monthly };
            List<string> cells = new List<string>();
            cells.Add(TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get(languageKey, fallback)));
            foreach (ClassifiedUsageSummary period in periods)
            {
                long value = period == null ? 0L : field == 3 ? period.InternetUploadBytes : field == 4 ? period.InternetDownloadBytes : MathHelpers.SafeAdd(period.InternetDownloadBytes, period.InternetUploadBytes);
                cells.Add(period != null && period.HasData ? value.ToString(System.Globalization.CultureInfo.InvariantCulture) : "\u2013");
            }
            return string.Join(";", cells.ToArray());
        }

        private static string InternetCsvValues(bool measured, long upload, long download)
        {
            if (!measured) return "\u2013;\u2013;\u2013";
            return upload.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" + download.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" + MathHelpers.SafeAdd(upload, download).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        private void ShowUsageWindow()
        {
            bool pausePopupTopMost = this.popupForm.Visible;
            if (pausePopupTopMost)
            {
                this.popupForm.SuspendTopMostEnforcement();
            }

            try
            {
                using (UsageSummaryForm usageSummaryForm = new UsageSummaryForm(
                    new Func<UsageWindowData>(this.CreateUsageWindowData),
                    new Func<bool>(this.ClearUsageData),
                    new Func<long, string>(bytes => TrafficUsageFormatter.FormatAmount(bytes)),
                    new Func<string, bool>(this.ExportUsageData)))
                {
                    if (this.popupForm.Visible)
                    {
                        usageSummaryForm.ShowDialog(this.popupForm);
                    }
                    else if (this.HasUsablePopupForm())
                    {
                        usageSummaryForm.ShowDialog(this.popupForm);
                    }
                    else
                    {
                        usageSummaryForm.ShowDialog();
                    }
                }
            }
            finally
            {
                if (pausePopupTopMost)
                {
                    this.popupForm.ResumeTopMostEnforcement(false);
                }
            }
        }
    }
}






