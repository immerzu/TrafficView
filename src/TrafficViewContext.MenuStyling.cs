using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        /// <summary>
        /// Rundet die Aussenkanten des Menuefensters (Hauptuebersicht).
        /// </summary>
        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        private void ApplyMenuRoundedCorners()
        {
            if (this.sharedMenu == null || !this.sharedMenu.IsHandleCreated)
            {
                return;
            }

            int preference = 2; // DWMWCP_ROUND
            int result = DwmSetWindowAttribute(this.sharedMenu.Handle, 33, ref preference, sizeof(int));
            if (result != 0)
            {
                this.ApplyMenuRoundedRegion();
            }
        }

        private void ApplyMenuRoundedRegion()
        {
            if (this.sharedMenu == null || !this.sharedMenu.IsHandleCreated || this.sharedMenu.Width <= 0 || this.sharedMenu.Height <= 0)
            {
                return;
            }

            int radius = Math.Max(6, this.sharedMenu.Font.Height / 3);
            using (System.Drawing.Drawing2D.GraphicsPath path = RoundedPathFactory.Create(
                new System.Drawing.Rectangle(0, 0, this.sharedMenu.Width, this.sharedMenu.Height),
                radius))
            {
                Region oldRegion = this.sharedMenu.Region;
                this.sharedMenu.Region = new Region(path);
                if (oldRegion != null)
                {
                    oldRegion.Dispose();
                }
            }
        }

        /// <summary>
        /// Einheitliche Abstaende fuer alle Menueeintraege (auch Untermenues).
        /// Die Werte skalieren mit der Menueschrift und damit mit der DPI-Einstellung.
        /// </summary>
        private void ApplyMenuSpacing(ToolStripItemCollection items)
        {
            if (items == null)
            {
                return;
            }

            int horizontal = Math.Max(6, this.sharedMenu.Font.Height / 4);
            int vertical = Math.Max(2, this.sharedMenu.Font.Height / 10);

            foreach (ToolStripItem item in items)
            {
                ToolStripMenuItem menuItem = item as ToolStripMenuItem;
                if (menuItem != null)
                {
                    menuItem.Padding = new Padding(horizontal, vertical, horizontal, vertical);
                    menuItem.Margin = Padding.Empty;
                    if (menuItem.HasDropDownItems)
                    {
                        this.ApplyMenuSpacing(menuItem.DropDownItems);
                    }

                    continue;
                }

                ToolStripSeparator separator = item as ToolStripSeparator;
                if (separator != null)
                {
                    separator.Margin = new Padding(0, Math.Max(2, vertical - 2), 0, Math.Max(2, vertical - 2));
                }
            }
        }
    }
}




