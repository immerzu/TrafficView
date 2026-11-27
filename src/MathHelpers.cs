using System;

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
    }
}
