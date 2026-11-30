using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Moderne, abgerundete Schaltflaeche mit dezentem Farbverlauf und Lichtkante.
    /// </summary>
    internal sealed class UsageActionButton : Button
    {
        private bool hovered;
        private bool pressed;

        internal UsageActionButton()
        {
            this.SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            this.FlatStyle = FlatStyle.Flat;
            this.FlatAppearance.BorderSize = 0;
            this.BackColor = Color.White;
            this.ForeColor = Color.FromArgb(31, 41, 55);
            this.Cursor = Cursors.Hand;
            this.UseVisualStyleBackColor = false;
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            this.hovered = true;
            this.Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            this.hovered = false;
            this.pressed = false;
            this.Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                this.pressed = true;
                this.Invalidate();
            }

            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            this.pressed = false;
            this.Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            this.ApplyRoundedRegion();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics graphics = pevent.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int inset = Math.Max(1, (int)(2F * scale));
            Rectangle bounds = new Rectangle(inset, inset, this.ClientSize.Width - (inset * 2), this.ClientSize.Height - (inset * 2) - 1);
            if (bounds.Width <= 2 || bounds.Height <= 2)
            {
                return;
            }

            int radius = Math.Max(3, (int)(4F * scale));
            Color top = this.pressed
                ? Color.FromArgb(220, 226, 234)
                : (this.hovered ? Color.FromArgb(243, 246, 250) : Color.White);
            Color bottom = this.pressed
                ? Color.FromArgb(220, 226, 234)
                : (this.hovered ? Color.FromArgb(243, 246, 250) : Color.FromArgb(230, 235, 241));

            using (GraphicsPath shadowPath = RoundedPathFactory.Create(
                new Rectangle(bounds.Left, bounds.Top + 1, bounds.Width, bounds.Height),
                radius))
            using (Brush shadow = new SolidBrush(Color.FromArgb(28, 0, 0, 0)))
            {
                graphics.FillPath(shadow, shadowPath);
            }

            using (GraphicsPath path = RoundedPathFactory.Create(bounds, radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(bounds, top, bottom, LinearGradientMode.Vertical))
                {
                    graphics.FillPath(brush, path);
                }

                using (Pen border = new Pen(Color.FromArgb(220, 228, 238), 1F))
                {
                    graphics.DrawPath(border, path);
                }

                using (Pen highlight = new Pen(Color.FromArgb(220, Color.White), 1F))
                {
                    graphics.DrawLine(highlight, bounds.Left + radius, bounds.Top + 1, bounds.Right - radius, bounds.Top + 1);
                }
            }

            Rectangle textBounds = new Rectangle(4, 0, this.ClientSize.Width - 8, this.ClientSize.Height);
            Color textColor = this.Enabled ? this.ForeColor : Color.FromArgb(160, 160, 160);
            TextRenderer.DrawText(
                graphics,
                this.Text,
                this.Font,
                textBounds,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private void ApplyRoundedRegion()
        {
            if (this.ClientSize.Width <= 2 || this.ClientSize.Height <= 2)
            {
                return;
            }

            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int radius = Math.Max(3, (int)(4F * scale));
            using (GraphicsPath path = RoundedPathFactory.Create(new Rectangle(0, 0, this.ClientSize.Width, this.ClientSize.Height), radius))
            {
                Region old = this.Region;
                this.Region = new Region(path);
                if (old != null)
                {
                    old.Dispose();
                }
            }
        }
    }
}






