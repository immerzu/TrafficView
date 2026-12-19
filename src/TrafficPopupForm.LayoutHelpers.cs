using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {
        private int ScaleValue(int value)
        {
            return Math.Max(
                1,
                (int)Math.Round(
                    DpiHelper.Scale(value, this.currentDpi) * this.GetPopupScaleFactor(),
                    MidpointRounding.AwayFromZero));
        }

        /// <summary>
        /// Skaliert eine Koordinate ohne Untergrenze: Null muss Null bleiben, sonst
        /// verschieben sich Nullpositionen bei 125/150 % um ein Pixel.
        /// </summary>
        private int ScaleOffset(int value)
        {
            return (int)Math.Round(
                DpiHelper.Scale(value, this.currentDpi) * this.GetPopupScaleFactor(),
                MidpointRounding.AwayFromZero);
        }

        private float ScaleFloat(float value)
        {
            return DpiHelper.Scale(value, this.currentDpi) * (float)this.GetPopupScaleFactor();
        }

        private double GetPopupScaleFactor()
        {
            double popupScaleFactor = Math.Max(0.5D, this.settings.PopupScalePercent / 100D);
            if (!this.IsTaskbarIntegrationActive())
            {
                return popupScaleFactor;
            }

            // In der Taskleiste darf die gespeicherte Popup-Skalierung ueber 100 %
            // das Overlay nicht hoeher als die nutzbare Taskleistenhoehe machen
            // (sonst "Kein Platz" trotz freier Flaeche). Die Desktop-Skalierung
            // bleibt unveraendert; die gespeicherte Einstellung wird nicht angefasst.
            return Math.Min(1D, popupScaleFactor) * this.GetTaskbarIntegrationScaleFactor();
        }

        // Zentraler DPI-abhaengiger Taskleistenrandabstand (TV-TASKBAR-002).
        // Wird NICHT mit dem Popup-/Taskleisten-Faktor skaliert, damit Groessen-
        // berechnung, Platzierung, Positionswiederherstellung und Diagnose
        // denselben Wert verwenden (vorher: Faktor 3, Platzierung 4 bei DPI 120).
        private int GetTaskbarInsetThickness()
        {
            return Math.Max(1, DpiHelper.Scale(TaskbarInsetThickness, this.currentDpi));
        }

        private double GetTaskbarIntegrationScaleFactor()
        {
            if (this.activeTaskbarSnapshot == null)
            {
                return 1D;
            }

            int taskbarThickness = this.activeTaskbarSnapshot.IsVertical
                ? this.activeTaskbarSnapshot.Bounds.Width
                : this.activeTaskbarSnapshot.Bounds.Height;
            int scaledTaskbarInsetThickness = this.GetTaskbarInsetThickness();
            int usableTaskbarThickness = Math.Max(
                1,
                taskbarThickness - (2 * scaledTaskbarInsetThickness));
            int baseThickness = DpiHelper.Scale(
                this.activeTaskbarSnapshot.IsVertical ? BaseClientWidth : BaseClientHeight,
                this.currentDpi);
            if (baseThickness <= 0)
            {
                return 1D;
            }

            double scaleFactor = Math.Max(0.42D, Math.Min(1.85D, usableTaskbarThickness / (double)baseThickness));
            return scaleFactor;
        }

        private bool IsTaskbarIntegrationActive()
        {
            return this.settings != null &&
                this.settings.TaskbarIntegrationEnabled &&
                this.activeTaskbarSnapshot != null &&
                !this.activeTaskbarSnapshot.IsHidden;
        }

        private Point GetPopupScaleAdjustedLocation(Rectangle previousBounds)
        {
            if (previousBounds.Width <= 0 || previousBounds.Height <= 0)
            {
                return this.Location;
            }

            Point previousCenter = GetRectangleCenter(previousBounds);
            long adjustedX = (long)previousCenter.X - (this.Width / 2L);
            long adjustedY = (long)previousCenter.Y - (this.Height / 2L);
            return new Point(
                ClampToInt32(adjustedX),
                ClampToInt32(adjustedY));
        }

        private void UpdateWindowRegion()
        {
            if (this.Width <= 0 || this.Height <= 0)
            {
                return;
            }

            Region previousRegion = this.Region;
            using (GraphicsPath path = CreateRoundedPath(
                new Rectangle(0, 0, this.Width, this.Height),
                this.ScaleValue(BaseWindowCornerRadius)))
            {
                this.Region = new Region(path);
            }

            this.staticSurfaceDirty = true;
            this.lastPresentedLocation = new Point(int.MinValue, int.MinValue);
            this.lastPresentedSize = Size.Empty;

            if (previousRegion != null)
            {
                previousRegion.Dispose();
            }
        }

        private static GraphicsPath CreateRoundedPath(Rectangle bounds, int radius)
        {
            return RoundedPathFactory.Create(bounds, radius);
        }

        private static GraphicsPath CreateRoundedPath(RectangleF bounds, float radius)
        {
            return RoundedPathFactory.Create(bounds, radius);
        }

        private static void DisposeFont(Font font)
        {
            if (font != null)
            {
                font.Dispose();
            }
        }
    }
}
