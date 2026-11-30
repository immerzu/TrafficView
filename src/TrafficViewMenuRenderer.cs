using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Flaches Menue-Rendering im Stil des Verbrauchsfensters:
    /// weisse Flaeche, dezente Rahmen, blaue Auswahl, klare Trennlinien.
    /// </summary>
    internal sealed class TrafficViewMenuRenderer : ToolStripProfessionalRenderer
    {
        private static readonly Color Accent = Color.FromArgb(30, 136, 229);
        private static readonly Color HoverFill = Color.FromArgb(234, 243, 253);
        private static readonly Color CheckedFill = Color.FromArgb(240, 247, 254);
        private static readonly Color TextColor = Color.FromArgb(42, 42, 42);
        private static readonly Color MutedTextColor = Color.FromArgb(150, 150, 150);
        private static readonly Color BorderColor = Color.FromArgb(220, 220, 220);
        private static readonly Color SeparatorColor = Color.FromArgb(232, 232, 232);

        internal TrafficViewMenuRenderer()
            : base(new TrafficViewMenuColorTable())
        {
            this.RoundedEdges = false;
        }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            using (Brush brush = new SolidBrush(Color.White))
            {
                e.Graphics.FillRectangle(brush, e.AffectedBounds);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            Rectangle bounds = new Rectangle(0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
            using (Pen pen = new Pen(BorderColor, 1F))
            {
                e.Graphics.DrawRectangle(pen, bounds);
            }
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item == null)
            {
                base.OnRenderMenuItemBackground(e);
                return;
            }

            bool selected = item.Selected && item.Enabled;
            bool isChecked = item.Checked;
            if (!selected && !isChecked)
            {
                return;
            }

            Rectangle bounds = new Rectangle(3, 1, Math.Max(0, item.Width - 7), Math.Max(0, item.Height - 3));
            int radius = Math.Max(3, item.Font.Height / 5);
            using (GraphicsPath path = RoundedPathFactory.Create(bounds, radius))
            using (Brush brush = new SolidBrush(selected ? HoverFill : CheckedFill))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush, path);
            }

            if (isChecked)
            {
                using (Brush accent = new SolidBrush(Accent))
                {
                    e.Graphics.FillRectangle(accent, bounds.Left, bounds.Top + 3, Math.Max(2, bounds.Width / 40), bounds.Height - 6);
                }
            }
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? TextColor : MutedTextColor;
            ToolStripMenuItem item = e.Item as ToolStripMenuItem;
            if (item != null && item.Checked && item.Enabled)
            {
                e.TextColor = Color.FromArgb(22, 82, 145);
            }

            base.OnRenderItemText(e);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            int left = e.Item.ContentRectangle.Left + 6;
            int right = e.Item.Width - 6;
            using (Pen pen = new Pen(SeparatorColor, 1F))
            {
                e.Graphics.DrawLine(pen, left, y, right, y);
            }
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle bounds = e.ImageRectangle;
            if (bounds.Width <= 0 || bounds.Height <= 0)
            {
                bounds = new Rectangle(6, (e.Item.Height - 12) / 2, 12, 12);
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Accent, Math.Max(2F, e.Item.Font.Height / 7F)))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;
                Point p1 = new Point(bounds.Left + 1, bounds.Top + (bounds.Height / 2));
                Point p2 = new Point(bounds.Left + (bounds.Width / 2) - 1, bounds.Bottom - 3);
                Point p3 = new Point(bounds.Right, bounds.Top + 2);
                e.Graphics.DrawLines(pen, new Point[] { p1, p2, p3 });
            }
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = Color.FromArgb(90, 90, 90);
            base.OnRenderArrow(e);
        }
    }

    internal sealed class TrafficViewMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Color.White; } }
        public override Color MenuBorder { get { return Color.FromArgb(220, 220, 220); } }
        public override Color MenuItemBorder { get { return Color.Transparent; } }
        public override Color MenuItemSelected { get { return Color.FromArgb(234, 243, 253); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(234, 243, 253); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(234, 243, 253); } }
        public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(234, 243, 253); } }
        public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(234, 243, 253); } }
        public override Color ImageMarginGradientBegin { get { return Color.White; } }
        public override Color ImageMarginGradientMiddle { get { return Color.White; } }
        public override Color ImageMarginGradientEnd { get { return Color.White; } }
        public override Color SeparatorDark { get { return Color.FromArgb(232, 232, 232); } }
        public override Color SeparatorLight { get { return Color.White; } }
        public override Color CheckBackground { get { return Color.FromArgb(240, 247, 254); } }
        public override Color CheckSelectedBackground { get { return Color.FromArgb(234, 243, 253); } }
        public override Color CheckPressedBackground { get { return Color.FromArgb(234, 243, 253); } }
    }
}
