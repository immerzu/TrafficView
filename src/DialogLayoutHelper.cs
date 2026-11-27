using System;
using System.Drawing;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Gemeinsame Dialog-Hilfen (DUP-037/040/059): Fensterstil, Textvermessung und
    /// Groessenkorrektur. Die Korrektur vergroessert nur und verkleinert nie.
    /// </summary>
    internal static class DialogLayoutHelper
    {
        internal static void ConfigureDialogForm(Form form, string accessibleName, bool includeControlBox)
        {
            if (form == null)
            {
                return;
            }

            form.FormBorderStyle = FormBorderStyle.FixedDialog;
            form.StartPosition = FormStartPosition.CenterScreen;
            form.ShowInTaskbar = false;
            form.MaximizeBox = false;
            form.MinimizeBox = false;
            form.ControlBox = includeControlBox;
            form.AutoScaleMode = AutoScaleMode.Dpi;
            form.Font = SystemFonts.MessageBoxFont;
            form.TopMost = false;
            form.AccessibleName = accessibleName;
            form.AccessibleRole = AccessibleRole.Dialog;
        }

        internal static Size MeasureSingleLineText(string text, Font font)
        {
            return TextRenderer.MeasureText(
                text ?? string.Empty,
                font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        internal static Size MeasureWrappedText(string text, Font font, int maximumWidth)
        {
            return TextRenderer.MeasureText(
                text ?? string.Empty,
                font,
                new Size(Math.Max(1, maximumWidth), int.MaxValue),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
        }

        /// <summary>
        /// Vergroessert die Breite, wenn die Controls mehr Platz brauchen. Liefert true,
        /// wenn die Groesse geaendert wurde (der Aufrufer muss dann neu layouten).
        /// </summary>
        internal static bool EnsureMinimumClientWidth(Form form, int requiredWidth)
        {
            if (form == null || requiredWidth <= form.ClientSize.Width)
            {
                return false;
            }

            form.ClientSize = new Size(requiredWidth, form.ClientSize.Height);
            return true;
        }

        /// <summary>
        /// Vergroessert die Hoehe, wenn die Controls mehr Platz brauchen. Verkleinert nie.
        /// </summary>
        internal static bool EnsureMinimumClientHeight(Form form, int requiredHeight)
        {
            if (form == null || requiredHeight <= form.ClientSize.Height)
            {
                return false;
            }

            form.ClientSize = new Size(form.ClientSize.Width, requiredHeight);
            return true;
        }
    }
}
