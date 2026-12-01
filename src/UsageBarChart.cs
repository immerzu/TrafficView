using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed class UsageBarGroup
    {
        public string Label = string.Empty;
        public string SubLabel = string.Empty;
        public DateTime StartDate;
        public DateTime EndDate;
        public bool IsFuture;
        public bool HasClassifiedData;
        public long IntranetDownloadBytes;
        public long IntranetUploadBytes;
        public long InternetDownloadBytes;
        public long InternetUploadBytes;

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
    }

    /// <summary>
    /// Gestapeltes Balkendiagramm fuer Tages- und Wochenverlauf.
    /// Internet-Upload gruen unten, Internet-Download blau oben, ohne externe Bibliothek.
    /// </summary>
    internal sealed class UsageBarChart : Control
    {
        private static readonly Color UploadColor = Color.FromArgb(67, 160, 71);
        private static readonly Color DownloadColor = Color.FromArgb(30, 136, 229);
        private static readonly Color AxisColor = Color.FromArgb(120, 120, 120);
        private static readonly Color GridColor = Color.FromArgb(230, 230, 230);

        private readonly List<UsageBarGroup> groups = new List<UsageBarGroup>();
        private readonly ToolTip toolTip = new ToolTip();
        private readonly Font axisLabelFont;
        private UsageSeriesMode mode = UsageSeriesMode.Total;
        private int lastTooltipIndex = -1;

        internal UsageBarChart()
        {
            this.axisLabelFont = new Font(this.Font.FontFamily, Math.Max(7F, this.Font.Size - 1.5F), FontStyle.Regular, GraphicsUnit.Point);
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = Color.White;
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        internal string LegendUpload = "Upload";
        internal string LegendDownload = "Download";
        internal string NoDataText = "keine Daten";
        internal string FutureText = "zukuenftig";
        internal string NoClassifiedHint = "Keine Internetmessung vorhanden";
        internal string NoClassifiedDetail = "Es liegen keine erfassten Internetverbrauchsdaten fuer diesen Zeitraum vor.";
        internal string UploadLabel = "Upload";
        internal string DownloadLabel = "Download";
        internal string TotalLabel = "Gesamt";

        internal UsageSeriesMode Mode
        {
            get { return this.mode; }
            set
            {
                if (this.mode != value)
                {
                    this.mode = value;
                    this.Invalidate();
                }
            }
        }

        internal void SetGroups(IEnumerable<UsageBarGroup> values)
        {
            this.groups.Clear();
            if (values != null)
            {
                this.groups.AddRange(values);
            }

            this.lastTooltipIndex = -1;
            this.Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int leftMargin = (int)(90F * scale);
            int rightMargin = (int)(12F * scale);
            int topMargin = (int)(12F * scale);
            int bottomMargin = (int)((this.Font.Height * 2) + 34F);

            Rectangle plot = new Rectangle(
                leftMargin,
                topMargin,
                Math.Max(10, this.ClientSize.Width - leftMargin - rightMargin),
                Math.Max(10, this.ClientSize.Height - topMargin - bottomMargin));

            Rectangle chartBounds = new Rectangle(1, 1, Math.Max(4, this.ClientSize.Width - 3), Math.Max(4, this.ClientSize.Height - 3));
            using (GraphicsPath cardPath = RoundedPathFactory.Create(chartBounds, Math.Max(5, (int)(8F * scale))))
            using (Brush cardBrush = new SolidBrush(Color.FromArgb(252, 253, 255)))
            using (Pen cardBorder = new Pen(Color.FromArgb(230, 237, 245), 1F))
            {
                graphics.FillPath(cardBrush, cardPath);
                graphics.DrawPath(cardBorder, cardPath);
            }

            bool anyClassified = false;
            long maxValue = 0L;
            for (int i = 0; i < this.groups.Count; i++)
            {
                UsageBarGroup group = this.groups[i];
                if (group.HasClassifiedData)
                {
                    anyClassified = true;
                }

                if (!group.IsFuture && group.HasClassifiedData)
                {
                    maxValue = Math.Max(maxValue, group.GetInternetValue(this.mode));
                }
            }

            if (!anyClassified)
            {
                this.DrawEmptyState(graphics, plot, scale);
                return;
            }

            AxisScale axis = AxisScale.Create(maxValue);
            using (Pen gridPen = new Pen(GridColor, 1F))
            using (Pen axisPen = new Pen(AxisColor, 1F))
            using (Brush labelBrush = new SolidBrush(AxisColor))
            {
                for (int tick = 0; tick <= 4; tick++)
                {
                    double value = axis.StepBytes * tick;
                    int y = plot.Bottom - (int)(plot.Height * (value / axis.TopBytes));
                    graphics.DrawLine(gridPen, plot.Left, y, plot.Right, y);
                    string text = FormatAxisValue(value);
                    SizeF size = graphics.MeasureString(text, this.Font);
                    graphics.DrawString(text, this.Font, labelBrush, plot.Left - size.Width - (4F * scale), y - (size.Height / 2F));
                }

                graphics.DrawLine(axisPen, plot.Left, plot.Bottom, plot.Right, plot.Bottom);
            }

            if (this.groups.Count == 0)
            {
                return;
            }

            float slotWidth = (float)plot.Width / this.groups.Count;
            float barWidth = Math.Min(slotWidth * 0.62F, 30F * scale);
            if (barWidth < 3F)
            {
                barWidth = Math.Max(2F, slotWidth * 0.62F);
            }

            using (Brush intranetBrush = new SolidBrush(UploadColor))
            using (Brush internetBrush = new SolidBrush(DownloadColor))
            using (Brush futureBrush = new SolidBrush(Color.FromArgb(150, 150, 150)))
            using (Brush noDataBrush = new SolidBrush(Color.FromArgb(175, 175, 175)))
            using (Pen noDataPen = new Pen(Color.FromArgb(160, 160, 160), 1.5F))
            using (Pen missingPen = new Pen(Color.FromArgb(170, 170, 170), 1.2F))
            using (Pen zeroPen = new Pen(Color.FromArgb(140, 140, 140), 2F))
            using (StringFormat centered = new StringFormat())
            {
                centered.Alignment = StringAlignment.Center;
                centered.LineAlignment = StringAlignment.Near;

                for (int i = 0; i < this.groups.Count; i++)
                {
                    UsageBarGroup group = this.groups[i];
                    float slotLeft = plot.Left + (slotWidth * i);
                    float barLeft = slotLeft + ((slotWidth - barWidth) / 2F);

                    long upload = this.mode == UsageSeriesMode.Download ? 0L : group.InternetUploadBytes;
                    long download = this.mode == UsageSeriesMode.Upload ? 0L : group.InternetDownloadBytes;
                    long total = upload + download;

                    if (!group.IsFuture && group.HasClassifiedData && total > 0L)
                    {
                        int uploadHeight = (int)Math.Round(plot.Height * ((double)upload / axis.TopBytes));
                        int downloadHeight = (int)Math.Round(plot.Height * ((double)download / axis.TopBytes));
                        uploadHeight = Math.Max(0, uploadHeight);
                        downloadHeight = Math.Max(0, downloadHeight);
                        if (upload > 0L && uploadHeight < 1)
                        {
                            uploadHeight = 1;
                        }

                        if (download > 0L && downloadHeight < 1)
                        {
                            downloadHeight = 1;
                        }

                        int bottom = plot.Bottom;
                        if (uploadHeight > 0)
                        {
                            Rectangle uploadRect = new Rectangle((int)barLeft, bottom - uploadHeight, (int)barWidth, uploadHeight);
                            using (LinearGradientBrush uploadGradient = new LinearGradientBrush(
                                uploadRect,
                                Lighten(UploadColor, 55),
                                UploadColor,
                                LinearGradientMode.Vertical))
                            {
                                graphics.FillRectangle(uploadGradient, uploadRect);
                            }

                            using (Pen highlight = new Pen(Color.FromArgb(120, Color.White), 1F))
                            {
                                graphics.DrawLine(highlight, uploadRect.Left, uploadRect.Top, uploadRect.Right, uploadRect.Top);
                            }

                            bottom -= uploadHeight;
                        }

                        if (downloadHeight > 0)
                        {
                            Rectangle downloadRect = new Rectangle((int)barLeft, bottom - downloadHeight, (int)barWidth, downloadHeight);
                            using (LinearGradientBrush downloadGradient = new LinearGradientBrush(
                                downloadRect,
                                Lighten(DownloadColor, 55),
                                DownloadColor,
                                LinearGradientMode.Vertical))
                            {
                                graphics.FillRectangle(downloadGradient, downloadRect);
                            }

                            using (Pen highlight = new Pen(Color.FromArgb(120, Color.White), 1F))
                            {
                                graphics.DrawLine(highlight, downloadRect.Left, downloadRect.Top, downloadRect.Right, downloadRect.Top);
                            }
                        }
                    }
                    else if (!group.IsFuture && group.HasClassifiedData && total == 0L)
                    {
                        graphics.DrawLine(zeroPen, barLeft, plot.Bottom - 1, barLeft + barWidth, plot.Bottom - 1);
                    }
                    else if (!group.IsFuture)
                    {
                        float markerSize = 5F * scale;
                        graphics.DrawEllipse(
                            missingPen,
                            barLeft + ((barWidth - markerSize) / 2F),
                            plot.Bottom - markerSize - 1F,
                            markerSize,
                            markerSize);
                    }

                    RectangleF labelBounds = new RectangleF(slotLeft, plot.Bottom + (4F * scale), slotWidth, (this.Font.Height + 2F) * scale);
                    Brush labelBrush = group.IsFuture ? futureBrush : noDataBrush;
                    if (!group.IsFuture && group.HasClassifiedData)
                    {
                        labelBrush = Brushes.Black;
                    }

                    Color labelColor = group.IsFuture
                        ? Color.FromArgb(150, 150, 150)
                        : (group.HasClassifiedData ? Color.Black : Color.FromArgb(175, 175, 175));
                    Rectangle labelRect = Rectangle.Round(labelBounds);
                    TextRenderer.DrawText(
                        graphics,
                        group.Label,
                        this.axisLabelFont,
                        labelRect,
                        labelColor,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    if (!string.IsNullOrEmpty(group.SubLabel))
                    {
                        RectangleF subBounds = new RectangleF(slotLeft, plot.Bottom + ((this.Font.Height + 5F) * scale), slotWidth, (this.Font.Height + 2F) * scale);
                        TextRenderer.DrawText(
                            graphics,
                            group.SubLabel,
                            this.axisLabelFont,
                            Rectangle.Round(subBounds),
                            labelColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                    }
                }
            }

            this.DrawLegend(graphics, plot, scale);
        }

        private void DrawEmptyState(Graphics graphics, Rectangle plot, float scale)
        {
            Rectangle frame = new Rectangle(1, 1, Math.Max(4, this.ClientSize.Width - 3), Math.Max(4, this.ClientSize.Height - 3));
            int cardWidth = Math.Min((int)(440F * scale), Math.Max(140, frame.Width - (int)(40F * scale)));
            int padding = (int)(16F * scale);
            int iconSize = (int)(10F * scale);
            int iconBlock = (iconSize * 2) + (int)(8F * scale);
            int textLeft = padding + iconBlock + (int)(12F * scale);
            int textWidth = Math.Max(80, cardWidth - textLeft - padding);

            using (Font titleFont = new Font(this.Font.FontFamily, Math.Max(8.5F, this.Font.Size + 0.5F), FontStyle.Bold, GraphicsUnit.Point))
            {
                Size titleSize = TextRenderer.MeasureText(
                    this.NoClassifiedHint,
                    titleFont,
                    new Size(textWidth, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                Size detailSize = TextRenderer.MeasureText(
                    this.NoClassifiedDetail,
                    this.Font,
                    new Size(textWidth, int.MaxValue),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                int contentHeight = titleSize.Height + (int)(6F * scale) + detailSize.Height;
                int cardHeight = Math.Max((int)(96F * scale), contentHeight + (padding * 2));
                cardHeight = Math.Min(cardHeight, Math.Max((int)(70F * scale), frame.Height - (int)(30F * scale)));

                Rectangle card = new Rectangle(
                    frame.Left + ((frame.Width - cardWidth) / 2),
                    frame.Top + ((frame.Height - cardHeight) / 2),
                    cardWidth,
                    cardHeight);

                using (GraphicsPath path = RoundedPathFactory.Create(card, Math.Max(5, (int)(9F * scale))))
                using (Brush fill = new SolidBrush(Color.FromArgb(246, 250, 254)))
                using (Pen border = new Pen(Color.FromArgb(219, 233, 246), 1F))
                {
                    graphics.FillPath(fill, path);
                    graphics.DrawPath(border, path);
                }

                int blockTop = card.Top + ((cardHeight - contentHeight) / 2);
                int iconX = card.Left + padding;
                using (Brush intranetBrush = new SolidBrush(UploadColor))
                using (Brush internetBrush = new SolidBrush(DownloadColor))
                {
                    graphics.FillRectangle(intranetBrush, iconX, blockTop + iconSize, iconSize, iconSize);
                    graphics.FillRectangle(internetBrush, iconX + iconSize + 2, blockTop, iconSize, (iconSize * 2) + 2);
                }

                int textX = card.Left + textLeft;
                Rectangle titleRect = new Rectangle(textX, blockTop, textWidth, titleSize.Height);
                using (Brush titleBrush = new SolidBrush(Color.FromArgb(30, 90, 150)))
                {
                    TextRenderer.DrawText(
                        graphics,
                        this.NoClassifiedHint,
                        titleFont,
                        titleRect,
                        Color.FromArgb(30, 90, 150),
                        TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
                }

                Rectangle detailRect = new Rectangle(textX, titleRect.Bottom + (int)(6F * scale), textWidth, detailSize.Height);
                TextRenderer.DrawText(
                    graphics,
                    this.NoClassifiedDetail,
                    this.Font,
                    detailRect,
                    Color.FromArgb(110, 125, 140),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            }
        }
        private void DrawLegend(Graphics graphics, Rectangle plot, float scale)
        {
            int y = this.ClientSize.Height - (int)(15F * scale);
            float x = plot.Left;
            using (StringFormat format = new StringFormat())
            {
                format.Alignment = StringAlignment.Near;
                format.LineAlignment = StringAlignment.Center;

                x = this.DrawLegendItem(graphics, x, y, UploadColor, this.LegendUpload, scale);
                x = this.DrawLegendItem(graphics, x + (16F * scale), y, DownloadColor, this.LegendDownload, scale);
                using (Pen noDataPen = new Pen(Color.FromArgb(160, 160, 160), 1.5F))
            using (Pen missingPen = new Pen(Color.FromArgb(170, 170, 170), 1.2F))
            using (Pen zeroPen = new Pen(Color.FromArgb(140, 140, 140), 2F))
                {
                    graphics.DrawLine(noDataPen, x + (16F * scale), y, x + (16F * scale) + (12F * scale), y);
                }

                using (Brush brush = new SolidBrush(Color.FromArgb(120, 120, 120)))
                {
                    graphics.DrawString(this.NoDataText, this.Font, brush, x + (34F * scale), y - (this.Font.Height / 2F));
                }
            }
        }

        private float DrawLegendItem(Graphics graphics, float x, int y, Color color, string text, float scale)
        {
            using (Brush brush = new SolidBrush(color))
            {
                graphics.FillRectangle(brush, x, y - (5F * scale), 10F * scale, 10F * scale);
            }

            using (Brush textBrush = new SolidBrush(Color.FromArgb(80, 80, 80)))
            {
                SizeF size = graphics.MeasureString(text, this.Font);
                graphics.DrawString(text, this.Font, textBrush, x + (14F * scale), y - (size.Height / 2F));
                return x + (14F * scale) + size.Width;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                this.toolTip.Dispose();
                this.axisLabelFont.Dispose();
            }

            base.Dispose(disposing);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);

            bool hasClassified = false;
            for (int i = 0; i < this.groups.Count; i++)
            {
                if (this.groups[i].HasClassifiedData)
                {
                    hasClassified = true;
                    break;
                }
            }

            if (!hasClassified)
            {
                this.lastTooltipIndex = -1;
                this.toolTip.Hide(this);
                return;
            }

            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int leftMargin = (int)(90F * scale);
            int rightMargin = (int)(12F * scale);
            int plotWidth = Math.Max(10, this.ClientSize.Width - leftMargin - rightMargin);
            float slotWidth = (float)plotWidth / this.groups.Count;
            int index = (int)((e.X - leftMargin) / slotWidth);
            if (e.X < leftMargin || index < 0 || index >= this.groups.Count)
            {
                this.lastTooltipIndex = -1;
                this.toolTip.Hide(this);
                return;
            }

            if (index == this.lastTooltipIndex)
            {
                return;
            }

            this.lastTooltipIndex = index;
            UsageBarGroup group = this.groups[index];
            this.toolTip.Show(this.BuildTooltip(group), this, e.X + (14 * (int)scale), e.Y + (14 * (int)scale), 6000);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            this.lastTooltipIndex = -1;
            this.toolTip.Hide(this);
        }

        private string BuildTooltip(UsageBarGroup group)
        {
            string dateRange = group.StartDate == group.EndDate
                ? group.StartDate.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture)
                : group.StartDate.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture) + " - " +
                  group.EndDate.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture);

            if (group.IsFuture)
            {
                return dateRange + Environment.NewLine + this.FutureText;
            }

            if (!group.HasClassifiedData)
            {
                return dateRange + Environment.NewLine + this.NoDataText;
            }

            return dateRange + Environment.NewLine +
                this.UploadLabel + ": " + FormatTooltipBytes(group.InternetUploadBytes) + Environment.NewLine +
                this.DownloadLabel + ": " + FormatTooltipBytes(group.InternetDownloadBytes) + Environment.NewLine +
                this.TotalLabel + ": " + FormatTooltipBytes(group.InternetDownloadBytes + group.InternetUploadBytes);
        }

        private static string FormatTooltipBytes(long bytes)
        {
            return FormatBytes(bytes) + " (" + bytes.ToString("N0", CultureInfo.CurrentCulture) + " B)";
        }

        private static Color Lighten(Color color, int amount)
        {
            return Color.FromArgb(
                Math.Min(255, color.R + amount),
                Math.Min(255, color.G + amount),
                Math.Min(255, color.B + amount));
        }
        internal static string FormatBytes(long bytes)
        {
            if (bytes <= 0L)
            {
                return "0 B";
            }

            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024D && unit < units.Length - 1)
            {
                value /= 1024D;
                unit++;
            }

            if (value >= 100D)
            {
                return value.ToString("0", CultureInfo.CurrentCulture) + " " + units[unit];
            }

            if (value >= 10D)
            {
                return value.ToString("0.0", CultureInfo.CurrentCulture) + " " + units[unit];
            }

            return value.ToString("0.00", CultureInfo.CurrentCulture) + " " + units[unit];
        }

        private static string FormatAxisValue(double bytes)
        {
            if (bytes <= 0D)
            {
                return "0";
            }

            string[] units = new string[] { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024D && unit < units.Length - 1)
            {
                value /= 1024D;
                unit++;
            }

            if (value >= 10D)
            {
                return value.ToString("0", CultureInfo.CurrentCulture) + " " + units[unit];
            }

            return value.ToString("0.0", CultureInfo.CurrentCulture) + " " + units[unit];
        }

        private sealed class AxisScale
        {
            public double StepBytes;
            public double TopBytes;

            public static AxisScale Create(long maxValue)
            {
                double safeMax = Math.Max(1D, maxValue * 1.08D);
                double roughStep = safeMax / 4D;
                double unit = 1D;
                while (roughStep >= 1024D)
                {
                    roughStep /= 1024D;
                    unit *= 1024D;
                }

                double niceStep;
                if (roughStep <= 1D)
                {
                    niceStep = 1D;
                }
                else if (roughStep <= 2D)
                {
                    niceStep = 2D;
                }
                else if (roughStep <= 5D)
                {
                    niceStep = 5D;
                }
                else
                {
                    niceStep = 10D;
                }

                AxisScale scale = new AxisScale();
                scale.StepBytes = niceStep * unit;
                scale.TopBytes = scale.StepBytes * 4D;
                if (scale.TopBytes < safeMax)
                {
                    scale.StepBytes = Math.Ceiling(safeMax / 4D);
                    scale.TopBytes = scale.StepBytes * 4D;
                }

                return scale;
            }
        }
    }
}









