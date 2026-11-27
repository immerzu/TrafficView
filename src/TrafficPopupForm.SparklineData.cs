using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {
        private TrafficHistorySample[] GetOverlaySparklineSamples()
        {
            if (this.cachedOverlaySparklineHistoryVersion == this.trafficHistoryVersion &&
                this.cachedOverlaySparklineSamples != null)
            {
                return this.cachedOverlaySparklineSamples;
            }

            TrafficHistorySample[] history = this.GetTrafficHistorySnapshot();
            TrafficHistorySample[] snapshot;
            if (history.Length <= 0)
            {
                snapshot = Array.Empty<TrafficHistorySample>();
            }
            else if (history.Length <= this.GetCurrentOverlaySparklinePointCount())
            {
                snapshot = history;
            }
            else
            {
                int overlaySparklinePointCount = this.GetCurrentOverlaySparklinePointCount();
                snapshot = new TrafficHistorySample[overlaySparklinePointCount];
                Array.Copy(
                    history,
                    history.Length - overlaySparklinePointCount,
                    snapshot,
                    0,
                    overlaySparklinePointCount);
            }

            this.cachedOverlaySparklineHistoryVersion = this.trafficHistoryVersion;
            this.cachedOverlaySparklineSamples = snapshot;
            return snapshot;
        }

        private static PointF[] CreateSparklinePoints(
            TrafficHistorySample[] samples,
            Rectangle bounds,
            double peakBytesPerSecond,
            bool useDownload,
            bool useMiniGraphLayout)
        {
            if (samples == null || samples.Length == 0)
            {
                return Array.Empty<PointF>();
            }

            PointF[] points = new PointF[samples.Length];
            float leftInset = useMiniGraphLayout
                ? Math.Min(Math.Max(0F, MiniGraphSparklineContentLeftInset), Math.Max(0F, bounds.Width - 2F))
                : 0F;
            float width = Math.Max(1F, bounds.Width - 1F - leftInset);
            float height = Math.Max(1F, bounds.Height - 1F);
            double peak = Math.Max(1D, peakBytesPerSecond);

            for (int i = 0; i < samples.Length; i++)
            {
                double value = useDownload
                    ? samples[i].DownloadBytesPerSecond
                    : samples[i].UploadBytesPerSecond;
                double ratio = Math.Max(0D, Math.Min(1D, value / peak));
                float x = bounds.Left + leftInset + ((samples.Length == 1)
                    ? 0F
                    : (width * i) / Math.Max(1, samples.Length - 1));
                float y = bounds.Bottom - 1 - (float)(ratio * height);
                points[i] = new PointF(
                    AlignToHalfPixel(x),
                    AlignToHalfPixel(y));
            }

            return RemoveConsecutiveDuplicatePoints(points);
        }

        private static PointF[] RemoveConsecutiveDuplicatePoints(PointF[] points)
        {
            if (points == null || points.Length <= 1)
            {
                return points ?? Array.Empty<PointF>();
            }

            List<PointF> filteredPoints = new List<PointF>(points.Length);
            PointF previousPoint = points[0];
            filteredPoints.Add(previousPoint);

            for (int index = 1; index < points.Length; index++)
            {
                PointF currentPoint = points[index];
                if (currentPoint != previousPoint)
                {
                    filteredPoints.Add(currentPoint);
                    previousPoint = currentPoint;
                }
            }

            return filteredPoints.Count == points.Length
                ? points
                : filteredPoints.ToArray();
        }



    }
}

