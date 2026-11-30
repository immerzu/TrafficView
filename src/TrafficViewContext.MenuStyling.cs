using System;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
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

