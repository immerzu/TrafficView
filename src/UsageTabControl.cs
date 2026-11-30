using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Flache, abgerundete Reiter mit blauer Auswahlkante.
    /// </summary>
    internal sealed class UsageTabControl : TabControl
    {
        private static readonly Color StripBack = Color.FromArgb(246, 249, 253);
        private static readonly Color TabBack = Color.FromArgb(237, 242, 248);
        private static readonly Color SelectedBack = Color.White;
        private static readonly Color Border = Color.FromArgb(214, 224, 235);
        private static readonly Color Accent = Color.FromArgb(30, 136, 229);

        internal float UiScale = 1F;

        internal UsageTabControl()
        {
            this.DrawMode = TabDrawMode.OwnerDrawFixed;
            this.SizeMode = TabSizeMode.Fixed;
            this.Appearance = TabAppearance.Normal;
            this.ItemSize = new Size(120, Math.Max(30, this.Font.Height + 14));
        }

        internal void RecalculateItemSize()
        {
            float dpiScale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int width = Math.Max(140, (int)Math.Round(180F * this.UiScale * dpiScale));
            for (int i = 0; i < this.TabPages.Count; i++)
            {
                Size size = TextRenderer.MeasureText(
                    this.TabPages[i].Text,
                    this.Font,
                    new Size(int.MaxValue, int.MaxValue),
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                width = Math.Max(width, size.Width + Math.Max(24, this.Font.Height * 2));
            }

            int height = Math.Max(this.Font.Height + 8, (int)Math.Round(38F * this.UiScale * dpiScale));
            this.ItemSize = new Size(width, height);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            bool selected = e.Index == this.SelectedIndex;
            Rectangle bounds = e.Bounds;

            using (Brush strip = new SolidBrush(StripBack))
            {
                e.Graphics.FillRectangle(strip, e.Bounds);
            }

            Rectangle tab = new Rectangle(bounds.Left, bounds.Top + 1, bounds.Width - 2, bounds.Height - 1);
            int radius = Math.Max(4, (int)(6F * scale));
            using (GraphicsPath path = RoundedPathFactory.Create(tab, radius))
            using (Brush fill = new SolidBrush(selected ? SelectedBack : TabBack))
            using (Pen pen = new Pen(Border, 1F))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(pen, path);
            }

            if (selected)
            {
                using (Brush accent = new SolidBrush(Accent))
                {
                    e.Graphics.FillRectangle(accent, tab.Left + 6, tab.Bottom - 2, tab.Width - 12, 2);
                }
            }

            TextRenderer.DrawText(
                e.Graphics,
                this.TabPages[e.Index].Text,
                this.Font,
                tab,
                selected ? Color.FromArgb(20, 62, 105) : Color.FromArgb(90, 102, 115),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
}





