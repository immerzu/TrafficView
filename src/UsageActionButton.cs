using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Vollstaendig selbst gezeichnete Schaltflaeche ohne native Button-Rahmen.
    /// Heller Verlauf, sanfte Rundung, Lichtkante und leichter 3D-Eindruck.
    /// </summary>
    internal sealed class UsageActionButton : Control, IButtonControl
    {
        private bool hovered;
        private bool pressed;
        private bool isDefault;

        internal UsageActionButton()
        {
            this.SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            this.TabStop = true;
            this.Cursor = Cursors.Hand;
            this.BackColor = Color.FromArgb(250, 251, 253);
            this.ForeColor = Color.FromArgb(31, 41, 55);
            this.AccessibleRole = AccessibleRole.PushButton;
        }

        public DialogResult DialogResult { get; set; }

        public void NotifyDefault(bool value)
        {
            if (this.isDefault != value)
            {
                this.isDefault = value;
                this.Invalidate();
            }
        }

        public void PerformClick()
        {
            if (this.Enabled)
            {
                this.OnClick(EventArgs.Empty);
            }
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            this.AccessibleName = this.Text;
            this.Invalidate();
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

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                this.pressed = true;
                this.Focus();
                this.Invalidate();
            }

            base.OnMouseDown(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && this.pressed)
            {
                this.pressed = false;
                this.Invalidate();
                if (this.ClientRectangle.Contains(e.Location))
                {
                    this.PerformClick();
                }
            }

            base.OnMouseUp(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                this.pressed = true;
                this.Invalidate();
                e.Handled = true;
            }

            base.OnKeyDown(e);
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                this.pressed = false;
                this.Invalidate();
                this.PerformClick();
                e.Handled = true;
            }

            base.OnKeyUp(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            this.Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics graphics = e.Graphics;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            Rectangle bounds = new Rectangle(1, 1, Math.Max(2, this.ClientSize.Width - 3), Math.Max(2, this.ClientSize.Height - 3));
            int radius = Math.Max(3, (int)(4F * scale));

            Color top;
            Color bottom;
            if (this.pressed)
            {
                top = Color.FromArgb(214, 221, 230);
                bottom = Color.FromArgb(206, 214, 224);
            }
            else if (this.hovered)
            {
                top = Color.FromArgb(247, 249, 252);
                bottom = Color.FromArgb(238, 242, 247);
            }
            else
            {
                top = Color.White;
                bottom = Color.FromArgb(230, 235, 241);
            }

            using (GraphicsPath path = RoundedPathFactory.Create(bounds, radius))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(bounds, top, bottom, LinearGradientMode.Vertical))
                {
                    graphics.FillPath(brush, path);
                }

                // Leichter 3D-Eindruck: helle Lichtkante oben, dezente Schattenkante unten.
                using (Pen topLight = new Pen(Color.FromArgb(245, Color.White), 1F))
                {
                    graphics.DrawLine(topLight, bounds.Left + radius, bounds.Top + 1, bounds.Right - radius, bounds.Top + 1);
                }

                using (Pen bottomShade = new Pen(Color.FromArgb(222, 229, 237), 1F))
                {
                    graphics.DrawLine(bottomShade, bounds.Left + radius, bounds.Bottom - 1, bounds.Right - radius, bounds.Bottom - 1);
                }

                using (Pen border = new Pen(this.Focused ? Color.FromArgb(150, 190, 230) : Color.FromArgb(214, 222, 232), 1F))
                {
                    graphics.DrawPath(border, path);
                }
            }

            Rectangle textBounds = new Rectangle(6, 0, Math.Max(4, this.ClientSize.Width - 12), this.ClientSize.Height);
            Color textColor = this.Enabled ? this.ForeColor : Color.FromArgb(160, 160, 160);
            TextRenderer.DrawText(
                graphics,
                this.Text,
                this.Font,
                textBounds,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }
}

