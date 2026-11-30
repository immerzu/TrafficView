using System;
using System.Drawing;
using System.Globalization;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {
        private Font classifiedFont;
        private bool classifiedDisplayAvailable;
        private double classifiedIntranetDownloadBytesPerSecond;
        private double classifiedIntranetUploadBytesPerSecond;
        private double classifiedInternetDownloadBytesPerSecond;
        private double classifiedInternetUploadBytesPerSecond;
        private string lastRenderedClassifiedSignature = string.Empty;

        internal bool ClassifiedDisplayAvailable
        {
            get { return this.classifiedDisplayAvailable; }
        }

        internal void SetClassifiedDisplayAvailable(bool available)
        {
            if (this.classifiedDisplayAvailable == available)
            {
                return;
            }

            this.classifiedDisplayAvailable = available;
            if (!available)
            {
                this.classifiedIntranetDownloadBytesPerSecond = 0D;
                this.classifiedIntranetUploadBytesPerSecond = 0D;
                this.classifiedInternetDownloadBytesPerSecond = 0D;
                this.classifiedInternetUploadBytesPerSecond = 0D;
            }

            this.RequestDynamicRepaint();
        }

        internal void ApplyClassifiedRates(
            double intranetDownloadBytesPerSecond,
            double intranetUploadBytesPerSecond,
            double internetDownloadBytesPerSecond,
            double internetUploadBytesPerSecond)
        {
            this.classifiedIntranetDownloadBytesPerSecond = Math.Max(0D, intranetDownloadBytesPerSecond);
            this.classifiedIntranetUploadBytesPerSecond = Math.Max(0D, intranetUploadBytesPerSecond);
            this.classifiedInternetDownloadBytesPerSecond = Math.Max(0D, internetDownloadBytesPerSecond);
            this.classifiedInternetUploadBytesPerSecond = Math.Max(0D, internetUploadBytesPerSecond);
            this.classifiedDisplayAvailable = true;
            this.RequestDynamicRepaint();
        }

        internal string BuildClassifiedSignature()
        {
            if (!this.classifiedDisplayAvailable)
            {
                return string.Empty;
            }

            return this.BuildClassifiedIntranetText() + "|" + this.BuildClassifiedInternetText();
        }

        private void RequestDynamicRepaint()
        {
            if (!this.IsHandleCreated || this.IsDisposed)
            {
                return;
            }

            try
            {
                this.Invalidate();
            }
            catch (Exception)
            {
            }
        }

        private string BuildClassifiedIntranetText()
        {
            return "I " +
                FormatCompactRate(this.classifiedIntranetDownloadBytesPerSecond) + "/" +
                FormatCompactRate(this.classifiedIntranetUploadBytesPerSecond);
        }

        private string BuildClassifiedInternetText()
        {
            return "N " +
                FormatCompactRate(this.classifiedInternetDownloadBytesPerSecond) + "/" +
                FormatCompactRate(this.classifiedInternetUploadBytesPerSecond);
        }

        private void DrawClassifiedTrafficTexts(Graphics graphics)
        {
            if (!this.classifiedDisplayAvailable || this.classifiedFont == null)
            {
                return;
            }

            Rectangle valueBounds = this.uploadValueLabel.Bounds;
            int left = this.downloadCaptionLabel.Bounds.Left;
            int top = valueBounds.Bottom;
            int width = this.downloadValueLabel.Bounds.Right - left;
            int bottom = this.ClientSize.Height - this.ScaleValue(2);
            int height = bottom - top;
            if (width < 20 || height < 6)
            {
                return;
            }

            int lineHeight = height / 2;
            Rectangle intranetBounds = new Rectangle(left, top, width, lineHeight);
            Rectangle internetBounds = new Rectangle(left, top + lineHeight, width, lineHeight);

            DrawTrafficText(
                graphics,
                this.BuildClassifiedIntranetText(),
                this.classifiedFont,
                this.GetUploadValueBaseColor(),
                intranetBounds,
                true,
                false);
            DrawTrafficText(
                graphics,
                this.BuildClassifiedInternetText(),
                this.classifiedFont,
                this.GetDownloadValueBaseColor(),
                internetBounds,
                true,
                false);
        }

        private static string FormatCompactRate(double bytesPerSecond)
        {
            if (bytesPerSecond < 1024D)
            {
                return "0";
            }

            string[] units = new string[] { "K", "M", "G" };
            double value = bytesPerSecond / 1024D;
            int unit = 0;
            while (value >= 1024D && unit < units.Length - 1)
            {
                value /= 1024D;
                unit++;
            }

            if (value >= 99.5D)
            {
                return Math.Round(value).ToString("0", CultureInfo.InvariantCulture) + units[unit];
            }

            if (value >= 9.95D)
            {
                return value.ToString("0", CultureInfo.InvariantCulture) + units[unit];
            }

            return value.ToString("0.0", CultureInfo.InvariantCulture) + units[unit];
        }
    }
}
