using System;

namespace TrafficView
{
    internal enum UsageSeriesMode
    {
        Total,
        Download,
        Upload
    }

    internal sealed class UsageDaySample
    {
        public DateTime Date;
        public long TotalDownloadBytes;
        public long TotalUploadBytes;
        public long IntranetDownloadBytes;
        public long IntranetUploadBytes;
        public long InternetDownloadBytes;
        public long InternetUploadBytes;
        public bool HasTotalData;
        public bool HasClassifiedData;
        public bool IsFuture;

        public bool HasAnyData
        {
            get { return this.HasTotalData || this.HasClassifiedData; }
        }

        public long GetIntranetValue(UsageSeriesMode mode)
        {
            switch (mode)
            {
                case UsageSeriesMode.Download:
                    return this.IntranetDownloadBytes;
                case UsageSeriesMode.Upload:
                    return this.IntranetUploadBytes;
                default:
                    return this.IntranetDownloadBytes + this.IntranetUploadBytes;
            }
        }

        public long GetInternetValue(UsageSeriesMode mode)
        {
            switch (mode)
            {
                case UsageSeriesMode.Download:
                    return this.InternetDownloadBytes;
                case UsageSeriesMode.Upload:
                    return this.InternetUploadBytes;
                default:
                    return this.InternetDownloadBytes + this.InternetUploadBytes;
            }
        }

        public long GetTotalValue(UsageSeriesMode mode)
        {
            return this.GetIntranetValue(mode) + this.GetInternetValue(mode);
        }
    }
}
