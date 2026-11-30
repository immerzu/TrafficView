using System;
using System.Collections.Generic;
using System.IO;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private UsageWindowData CreateUsageWindowData()
        {
            // Speicherung anstossen und Summen unter demselben Schutz lesen; die
            // ausstehenden Zeilen sind in den Summen enthalten.
            this.trafficUsageLog.RequestFlush();

            TrafficUsageSummaries summaries = this.trafficUsageLog.GetSummaries(this.settings);
            ClassifiedUsageSummaries classified = this.GetClassifiedUsageSummaries();

            DateTime now = DateTime.Now;
            DateTime monthStart = new DateTime(now.Year, now.Month, 1);
            DateTime monthEnd = monthStart.AddMonths(1).AddDays(-1);
            string adapterKey = TrafficUsageLog.GetAdapterKey(this.settings);
            Dictionary<DateTime, long[]> totalDays = this.trafficUsageLog.GetDailyTotals(adapterKey, monthStart);
            Dictionary<DateTime, long[]> classifiedDays = this.classifiedUsageLog != null
                ? this.classifiedUsageLog.GetDailyTotals(adapterKey, monthStart)
                : new Dictionary<DateTime, long[]>();

            List<UsageDaySample> days = new List<UsageDaySample>();
            for (int day = 1; day <= monthEnd.Day; day++)
            {
                DateTime date = new DateTime(monthStart.Year, monthStart.Month, day);
                UsageDaySample sample = new UsageDaySample();
                sample.Date = date;
                sample.IsFuture = date > now.Date;

                long[] totalValues;
                if (totalDays.TryGetValue(date, out totalValues))
                {
                    sample.TotalDownloadBytes = totalValues[0];
                    sample.TotalUploadBytes = totalValues[1];
                    sample.HasTotalData = true;
                }

                long[] classifiedValues;
                if (classifiedDays.TryGetValue(date, out classifiedValues))
                {
                    sample.IntranetDownloadBytes = classifiedValues[0];
                    sample.IntranetUploadBytes = classifiedValues[1];
                    sample.InternetDownloadBytes = classifiedValues[2];
                    sample.InternetUploadBytes = classifiedValues[3];
                    sample.HasClassifiedData = true;
                }

                days.Add(sample);
            }

            return new UsageWindowData(
                this.settings.GetAdapterDisplayName(),
                summaries.Daily,
                summaries.Monthly,
                summaries.Weekly,
                summaries.IsIncomplete,
                classified,
                days,
                monthStart,
                monthEnd);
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
                DateTime exportTimestampLocal = DateTime.Now;
                List<string> csvLines = new List<string>();
                string adapterDisplayName = usageWindowData.AdapterDisplayName ?? string.Empty;

                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.AdapterCaption", "Internetverbindung:").TrimEnd(':')),
                    TrafficUsageFormatter.EscapeCsvValue(adapterDisplayName)));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.PeriodCaption", "Zeitraum")),
                    TrafficUsageFormatter.EscapeCsvValue(usageWindowData.PeriodStartLocal.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.CurrentCulture) + " - " + usageWindowData.PeriodEndLocal.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.CurrentCulture))));
                csvLines.Add(string.Empty);
                csvLines.Add(string.Join(";",
                    string.Empty,
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.ColumnDaily", "Täglich")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.ColumnWeekly", "Wöchentlich")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.ColumnMonthly", "Monatlich"))));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowPeriodStart", "Beginn")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatPeriodStart(exportTimestampLocal, TrafficUsagePeriod.Daily)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatPeriodStart(exportTimestampLocal, TrafficUsagePeriod.Weekly)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatPeriodStart(exportTimestampLocal, TrafficUsagePeriod.Monthly))));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowPeriodEnd", "Ende")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatPeriodEnd(exportTimestampLocal)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatPeriodEnd(exportTimestampLocal)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatPeriodEnd(exportTimestampLocal))));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowIntranetUpload", "Intranet-Upload", usageWindowData.Classified, 0));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowIntranetDownload", "Intranet-Download", usageWindowData.Classified, 1));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowIntranetTotal", "Intranet-Summe", usageWindowData.Classified, 2));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowInternetUpload", "Internet-Upload", usageWindowData.Classified, 3));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowInternetDownload", "Internet-Download", usageWindowData.Classified, 4));
                csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowInternetTotal", "Internet-Summe", usageWindowData.Classified, 5));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowTotalUpload", "Gesamt-Upload")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.DailySummary.UploadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.WeeklySummary.UploadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.MonthlySummary.UploadBytes, System.Globalization.CultureInfo.InvariantCulture))));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowTotalDownload", "Gesamt-Download")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.DailySummary.DownloadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.WeeklySummary.DownloadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.MonthlySummary.DownloadBytes, System.Globalization.CultureInfo.InvariantCulture))));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowTotalSum", "Gesamt-Summe")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.DailySummary.TotalBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.WeeklySummary.TotalBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.MonthlySummary.TotalBytes, System.Globalization.CultureInfo.InvariantCulture))));
                csvLines.Add(string.Empty);
                csvLines.Add(TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.DailySection", "Tageswerte (aktueller Monat)")));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.ColumnDate", "Datum")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowIntranetDownload", "Intranet-Download")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowIntranetUpload", "Intranet-Upload")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowInternetDownload", "Internet-Download")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowInternetUpload", "Internet-Upload")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowTotalDownload", "Gesamt-Download")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowTotalUpload", "Gesamt-Upload")),
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.SummaryTotal", "Gesamt"))));
                if (usageWindowData.Days != null)
                {
                    string missingCell = "\u2013";
                    foreach (UsageDaySample daySample in usageWindowData.Days)
                    {
                        string dateText = daySample.Date.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.CurrentCulture);
                        if (daySample.IsFuture)
                        {
                            csvLines.Add(string.Join(";", TrafficUsageFormatter.EscapeCsvValue(dateText), missingCell, missingCell, missingCell, missingCell, missingCell, missingCell, missingCell));
                            continue;
                        }

                        bool hasClassified = daySample.HasClassifiedData;
                        bool hasTotal = daySample.HasTotalData;
                        csvLines.Add(string.Join(";",
                            TrafficUsageFormatter.EscapeCsvValue(dateText),
                            TrafficUsageFormatter.EscapeCsvValue(hasClassified ? TrafficUsageFormatter.FormatAmount(daySample.IntranetDownloadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell),
                            TrafficUsageFormatter.EscapeCsvValue(hasClassified ? TrafficUsageFormatter.FormatAmount(daySample.IntranetUploadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell),
                            TrafficUsageFormatter.EscapeCsvValue(hasClassified ? TrafficUsageFormatter.FormatAmount(daySample.InternetDownloadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell),
                            TrafficUsageFormatter.EscapeCsvValue(hasClassified ? TrafficUsageFormatter.FormatAmount(daySample.InternetUploadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell),
                            TrafficUsageFormatter.EscapeCsvValue(hasTotal ? TrafficUsageFormatter.FormatAmount(daySample.TotalDownloadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell),
                            TrafficUsageFormatter.EscapeCsvValue(hasTotal ? TrafficUsageFormatter.FormatAmount(daySample.TotalUploadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell),
                            TrafficUsageFormatter.EscapeCsvValue(hasTotal ? TrafficUsageFormatter.FormatAmount(daySample.TotalDownloadBytes + daySample.TotalUploadBytes, System.Globalization.CultureInfo.InvariantCulture) : missingCell)));
                    }
                }
                if (TrafficUsageLog.IsInternalUsagePath(targetPath))
                {
                    AppLog.WarnOnce(
                        "traffic-usage-window-export-target-conflicts-with-usage-storage",
                        string.Format(
                            "Verbrauchsdaten-Export nach '{0}' wurde blockiert, weil das Ziel mit einer internen Verbrauchsdatei kollidiert.",
                            targetPath));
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
            bool hasData = classified != null && classified.HasData;
            long daily = 0L;
            long weekly = 0L;
            long monthly = 0L;
            if (hasData)
            {
                switch (field)
                {
                    case 0:
                        daily = classified.Daily.IntranetUploadBytes;
                        weekly = classified.Weekly.IntranetUploadBytes;
                        monthly = classified.Monthly.IntranetUploadBytes;
                        break;
                    case 1:
                        daily = classified.Daily.IntranetDownloadBytes;
                        weekly = classified.Weekly.IntranetDownloadBytes;
                        monthly = classified.Monthly.IntranetDownloadBytes;
                        break;
                    case 2:
                        daily = classified.Daily.IntranetDownloadBytes + classified.Daily.IntranetUploadBytes;
                        weekly = classified.Weekly.IntranetDownloadBytes + classified.Weekly.IntranetUploadBytes;
                        monthly = classified.Monthly.IntranetDownloadBytes + classified.Monthly.IntranetUploadBytes;
                        break;
                    case 3:
                        daily = classified.Daily.InternetUploadBytes;
                        weekly = classified.Weekly.InternetUploadBytes;
                        monthly = classified.Monthly.InternetUploadBytes;
                        break;
                    case 4:
                        daily = classified.Daily.InternetDownloadBytes;
                        weekly = classified.Weekly.InternetDownloadBytes;
                        monthly = classified.Monthly.InternetDownloadBytes;
                        break;
                    default:
                        daily = classified.Daily.InternetDownloadBytes + classified.Daily.InternetUploadBytes;
                        weekly = classified.Weekly.InternetDownloadBytes + classified.Weekly.InternetUploadBytes;
                        monthly = classified.Monthly.InternetDownloadBytes + classified.Monthly.InternetUploadBytes;
                        break;
                }
            }

            string missing = "\u2013";
            return string.Join(";",
                TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get(languageKey, fallback)),
                TrafficUsageFormatter.EscapeCsvValue(hasData ? TrafficUsageFormatter.FormatAmount(daily, System.Globalization.CultureInfo.InvariantCulture) : missing),
                TrafficUsageFormatter.EscapeCsvValue(hasData ? TrafficUsageFormatter.FormatAmount(weekly, System.Globalization.CultureInfo.InvariantCulture) : missing),
                TrafficUsageFormatter.EscapeCsvValue(hasData ? TrafficUsageFormatter.FormatAmount(monthly, System.Globalization.CultureInfo.InvariantCulture) : missing));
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






