using System;
using System.Collections.Generic;

namespace TrafficView
{
    /// <summary>
    /// Gemeinsame Klemmsemantik (DUP-038). Ersetzt die frueheren Kopien in
    /// RenderingHelpers, TaskbarPlacementBands und MonitorSettings.
    /// </summary>
    internal static class MathHelpers
    {
        internal static double Clamp01(double value)
        {
            if (value <= 0D)
            {
                return 0D;
            }

            if (value >= 1D)
            {
                return 1D;
            }

            return value;
        }

        internal static float Clamp01(float value)
        {
            if (value <= 0F)
            {
                return 0F;
            }

            if (value >= 1F)
            {
                return 1F;
            }

            return value;
        }

        internal static int ClampInt(int value, int minimum, int maximum)
        {
            if (value < minimum)
            {
                return minimum;
            }

            if (value > maximum)
            {
                return maximum;
            }

            return value;
        }

        /// <summary>
        /// Addiert zwei Bytewerte ohne Ueberlauf (DUP-016).
        /// </summary>
        internal static long SafeAdd(long left, long right)
        {
            if (left > long.MaxValue - right)
            {
                return long.MaxValue;
            }

            return Math.Max(0L, left) + Math.Max(0L, right);
        }

        /// <summary>
        /// Wochenbeginn fest am Montag, unabhaengig von der Systemregion (DUP-015).
        /// </summary>
        internal static DateTime GetStartOfWeek(DateTime dateTime)
        {
            int offset = ((int)dateTime.DayOfWeek + 6) % 7;
            return dateTime.Date.AddDays(-offset);
        }

        /// <summary>
        /// Robustes Perzentil statt Maximum: einzelne Bursts verfaelschen die
        /// Kalibrierungsspitze nicht mehr. Leere Eingabe ergibt 0.
        /// </summary>
        internal static double RobustPeak(IList<double> samples, double percentile)
        {
            if (samples == null || samples.Count == 0)
            {
                return 0D;
            }

            List<double> sorted = new List<double>(samples);
            sorted.Sort();
            double clamped = Math.Max(0D, Math.Min(1D, percentile));
            int index = (int)Math.Floor((sorted.Count - 1) * clamped);
            return sorted[index];
        }
    }
}
