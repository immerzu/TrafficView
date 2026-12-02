using System;

namespace TrafficView
{
    /// <summary>
    /// Reine Regeln der Internet-Kalibration (TV-CAL-001): Gueltigkeit eines
    /// klassifizierten Messwerts und Umrechnung der Zaehlerdifferenz in Raten.
    /// Bewusst ohne UI und ohne Netzwerkzugriff, damit die Regeln testbar bleiben.
    /// </summary>
    internal static class CalibrationInternetPolicy
    {
        internal const double MaximumSampleAgeSeconds = 3D;
        internal const double MaximumSampleIntervalSeconds = 5D;

        internal static bool IsUsable(bool hasPhysicalAdapter, DateTime receivedUtc, DateTime nowUtc)
        {
            if (!hasPhysicalAdapter || receivedUtc == DateTime.MinValue)
            {
                return false;
            }

            double ageSeconds = (nowUtc - receivedUtc).TotalSeconds;
            return ageSeconds >= 0D && ageSeconds <= MaximumSampleAgeSeconds;
        }

        internal static bool TryComputeRates(
            long downloadDelta,
            long uploadDelta,
            double elapsedSeconds,
            out double downloadBytesPerSecond,
            out double uploadBytesPerSecond)
        {
            downloadBytesPerSecond = 0D;
            uploadBytesPerSecond = 0D;

            if (elapsedSeconds <= 0D || elapsedSeconds > MaximumSampleIntervalSeconds)
            {
                return false;
            }

            if (downloadDelta < 0L || uploadDelta < 0L)
            {
                return false;
            }

            downloadBytesPerSecond = downloadDelta / elapsedSeconds;
            uploadBytesPerSecond = uploadDelta / elapsedSeconds;
            return true;
        }
    }
}
