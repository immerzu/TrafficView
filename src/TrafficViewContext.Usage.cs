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

            return new UsageWindowData(
                this.settings.GetAdapterDisplayName(),
                summaries.Daily,
                summaries.Monthly,
                summaries.Weekly,
                summaries.IsIncomplete,
                classified);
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
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowUpload", "Upload")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.DailySummary.UploadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.WeeklySummary.UploadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.MonthlySummary.UploadBytes, System.Globalization.CultureInfo.InvariantCulture))));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowDownload", "Download")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.DailySummary.DownloadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.WeeklySummary.DownloadBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.MonthlySummary.DownloadBytes, System.Globalization.CultureInfo.InvariantCulture))));
                csvLines.Add(string.Join(";",
                    TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get("UsageWindow.RowTotal", "Gesamt")),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.DailySummary.TotalBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.WeeklySummary.TotalBytes, System.Globalization.CultureInfo.InvariantCulture)),
                    TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(usageWindowData.MonthlySummary.TotalBytes, System.Globalization.CultureInfo.InvariantCulture))));

                ClassifiedUsageSummaries classified = usageWindowData.Classified;
                if (classified != null && classified.HasData)
                {
                    csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowIntranetDownload", "Intranet-Download", classified, 0));
                    csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowIntranetUpload", "Intranet-Upload", classified, 1));
                    csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowInternetDownload", "Internet-Download", classified, 2));
                    csvLines.Add(BuildClassifiedCsvLine("UsageWindow.RowInternetUpload", "Internet-Upload", classified, 3));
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
            long daily;
            long weekly;
            long monthly;
            switch (field)
            {
                case 0:
                    daily = classified.Daily.IntranetDownloadBytes;
                    weekly = classified.Weekly.IntranetDownloadBytes;
                    monthly = classified.Monthly.IntranetDownloadBytes;
                    break;
                case 1:
                    daily = classified.Daily.IntranetUploadBytes;
                    weekly = classified.Weekly.IntranetUploadBytes;
                    monthly = classified.Monthly.IntranetUploadBytes;
                    break;
                case 2:
                    daily = classified.Daily.InternetDownloadBytes;
                    weekly = classified.Weekly.InternetDownloadBytes;
                    monthly = classified.Monthly.InternetDownloadBytes;
                    break;
                default:
                    daily = classified.Daily.InternetUploadBytes;
                    weekly = classified.Weekly.InternetUploadBytes;
                    monthly = classified.Monthly.InternetUploadBytes;
                    break;
            }

            return string.Join(";",
                TrafficUsageFormatter.EscapeCsvValue(UiLanguage.Get(languageKey, fallback)),
                TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(daily, System.Globalization.CultureInfo.InvariantCulture)),
                TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(weekly, System.Globalization.CultureInfo.InvariantCulture)),
                TrafficUsageFormatter.EscapeCsvValue(TrafficUsageFormatter.FormatAmount(monthly, System.Globalization.CultureInfo.InvariantCulture)));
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


