using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Kompakte Summenkarte fuer den Reiter Uebersicht.
    /// </summary>
    internal sealed class UsageSummaryCard : Control
    {
        private string title = string.Empty;
        private string value = string.Empty;
        private Color accentColor = Color.FromArgb(96, 96, 96);

        internal UsageSummaryCard()
        {
            this.DoubleBuffered = true;
            this.ResizeRedraw = true;
            this.BackColor = Color.White;
            this.SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        }

        internal string Title
        {
            get { return this.title; }
            set { this.title = value ?? string.Empty; this.Invalidate(); }
        }

        internal string Value
        {
            get { return this.value; }
            set { this.value = value ?? string.Empty; this.Invalidate(); }
        }

        internal Color AccentColor
        {
            get { return this.accentColor; }
            set { this.accentColor = value; this.Invalidate(); }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);

            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle bounds = new Rectangle(0, 0, this.ClientSize.Width - 1, this.ClientSize.Height - 1);
            int radius = Math.Max(4, (int)(7F * (this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F)));

            Rectangle shadowBounds = new Rectangle(bounds.Left + 1, bounds.Top + 2, bounds.Width, bounds.Height);
            using (GraphicsPath shadowPath = RoundedPathFactory.Create(shadowBounds, radius))
            using (Brush shadow = new SolidBrush(Color.FromArgb(18, 40, 70, 110)))
            {
                graphics.FillPath(shadow, shadowPath);
            }

            using (GraphicsPath path = RoundedPathFactory.Create(bounds, radius))
            using (LinearGradientBrush background = new LinearGradientBrush(
                bounds,
                Blend(Colour.White, this.accentColor, 0.16F),
                Blend(Colour.White, this.accentColor, 0.04F),
                LinearGradientMode.Vertical))
            using (Pen border = new Pen(Blend(Colour.White, this.accentColor, 0.40F), 1F))
            {
                graphics.FillPath(background, path);
                graphics.DrawPath(border, path);
                using (Pen highlight = new Pen(Color.FromArgb(170, Color.White), 1F))
                {
                    graphics.DrawLine(highlight, bounds.Left + radius, bounds.Top + 1, bounds.Right - radius, bounds.Top + 1);
                }
            }

            int barWidth = Math.Max(4, (int)(5F * (this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F)));
            using (Brush bar = new SolidBrush(this.accentColor))
            {
                graphics.FillRectangle(bar, 1, 1, barWidth, this.ClientSize.Height - 2);
            }

            int padding = Math.Max(8, (int)(10F * (this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F)));
            Rectangle titleBounds = new Rectangle(padding + barWidth, padding / 2, this.ClientSize.Width - padding - barWidth - 4, this.Font.Height + 2);
            using (Brush titleBrush = new SolidBrush(Color.FromArgb(96, 96, 96)))
            {
                graphics.DrawString(this.title, this.Font, titleBrush, titleBounds);
            }

            using (Font valueFont = new Font(this.Font.FontFamily, this.Font.Size * 1.45F, FontStyle.Bold, GraphicsUnit.Point))
            using (Brush valueBrush = new SolidBrush(Blend(Colour.Black, this.accentColor, 0.45F)))
            {
                Rectangle valueBounds = new Rectangle(
                    padding + barWidth,
                    titleBounds.Bottom + 1,
                    this.ClientSize.Width - padding - barWidth - 4,
                    this.ClientSize.Height - titleBounds.Bottom - padding / 2);
                using (StringFormat format = new StringFormat())
                {
                    format.Alignment = StringAlignment.Near;
                    format.LineAlignment = StringAlignment.Center;
                    graphics.DrawString(this.value, valueFont, valueBrush, valueBounds, format);
                }
            }
        }

        private static Color Blend(Color from, Color to, float factor)
        {
            int red = (int)(from.R + ((to.R - from.R) * factor));
            int green = (int)(from.G + ((to.G - from.G) * factor));
            int blue = (int)(from.B + ((to.B - from.B) * factor));
            return Color.FromArgb(red, green, blue);
        }

        private static class Colour
        {
            internal static readonly Color White = Color.White;
            internal static readonly Color Black = Color.Black;
        }
    }
}

