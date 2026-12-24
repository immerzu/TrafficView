using System;
using System.Drawing;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {

        /// <summary>
        /// Aeussere sichtbare Begrenzung des Rundinstruments fuer die aktuelle Darstellung.
        /// Die MiniGraph-/MiniSoft-Ringe liegen innerhalb des Meter-Rechtecks; die linke
        /// Textplatte auf hellen Taskleisten darf hoechstens so hoch wie dieser sichtbare
        /// Kreisdurchmesser sein.
        /// </summary>
        private Rectangle GetVisibleTaskbarRingBounds(Rectangle meterBounds)
        {
            if (meterBounds.Width <= 0 || meterBounds.Height <= 0)
            {
                return Rectangle.Empty;
            }

            float sharedRingWidth = this.GetSharedRingWidth();
            RectangleF sharedRingBounds = this.CreateInsetBounds(meterBounds, sharedRingWidth / 2F);
            if (this.IsMiniGraphDisplayMode())
            {
                return Rectangle.Round(GetStableArcBounds(sharedRingBounds));
            }

            if (this.IsMiniSoftLikeDisplayMode())
            {
                float gapBetweenRings = Math.Max(this.ScaleFloat(1.0F), sharedRingWidth * MiniSoftDualRingInnerGapFactor);
                float downloadWeight = this.GetChannelRingWeight(true);
                float uploadWeight = this.GetChannelRingWeight(false);
                float totalWeight = downloadWeight + uploadWeight;
                float usableBand = Math.Max(2.4F, sharedRingWidth - gapBetweenRings);
                float weightUnit = usableBand / Math.Max(0.1F, totalWeight);
                float downloadStrokeWidth = Math.Max(4.2F, weightUnit * downloadWeight * 2.52F) + this.ScaleFloat(2F);
                float outwardExpansion = this.IsTaskbarIntegrationActive()
                    ? this.ScaleFloat(TaskbarIntegratedDownloadRingOutwardExpansion)
                    : 0F;
                downloadStrokeWidth += outwardExpansion;
                RectangleF stableBounds = GetStableArcBounds(sharedRingBounds);
                RectangleF downloadBounds = GetStableArcBounds(
                    InflateRectangle(stableBounds, -Math.Max(0F, (downloadStrokeWidth / 2F) - this.ScaleFloat(1F) - outwardExpansion)));
                return Rectangle.Round(InflateRectangle(downloadBounds, downloadStrokeWidth / 2F));
            }

            return Rectangle.Round(InflateRectangle(GetStableArcBounds(sharedRingBounds), sharedRingWidth / 2F));
        }

        private void GetLightTaskbarTextPlateVerticalBounds(Rectangle meterBounds, out int top, out int bottom)
        {
            Rectangle visibleRingBounds = this.GetVisibleTaskbarRingBounds(meterBounds);
            int visibleDiameter = Math.Min(visibleRingBounds.Width, visibleRingBounds.Height);
            if (visibleDiameter > 0 && visibleDiameter <= meterBounds.Height)
            {
                top = meterBounds.Top + ((meterBounds.Height - visibleDiameter) / 2);
                bottom = top + visibleDiameter;
                return;
            }

            top = meterBounds.Top;
            bottom = meterBounds.Bottom;
        }

        private void DrawInterleavedTrafficRing(
            Graphics graphics,
            RectangleF bounds,
            float strokeWidth,
            double downloadFillRatio,
            double uploadFillRatio,
            Color downloadTrackColor,
            Color uploadTrackColor,
            Color downloadStartColor,
            Color downloadEndColor,
            Color uploadStartColor,
            Color uploadEndColor,
            bool drawTracks)
        {
            if (this.IsMiniSoftLikeDisplayMode())
            {
                int segmentCount = RingSegmentCount;
                float slotSweep = 360F / segmentCount;
                float downloadSegmentSweep = slotSweep;
                float uploadSegmentSweep = slotSweep;
                float gapBetweenRings = Math.Max(this.ScaleFloat(1.0F), strokeWidth * MiniSoftDualRingInnerGapFactor);
                float downloadWeight = this.GetChannelRingWeight(true);
                float uploadWeight = this.GetChannelRingWeight(false);
                float totalWeight = downloadWeight + uploadWeight;
                float usableBand = Math.Max(2.4F, strokeWidth - gapBetweenRings);
                float weightUnit = usableBand / Math.Max(0.1F, totalWeight);
                float downloadStrokeWidth = Math.Max(4.2F, weightUnit * downloadWeight * 2.52F) + this.ScaleFloat(2F);
                float uploadOffsetDownloadStrokeWidth = downloadStrokeWidth;
                float downloadOutwardExpansion = this.IsTaskbarIntegrationActive()
                    ? this.ScaleFloat(TaskbarIntegratedDownloadRingOutwardExpansion)
                    : 0F;
                downloadStrokeWidth += downloadOutwardExpansion;
                float uploadStrokeWidth = Math.Max(2.4F, weightUnit * uploadWeight * 1.18F);

                RectangleF stableBounds = GetStableArcBounds(bounds);
                RectangleF downloadBounds = GetStableArcBounds(
                    InflateRectangle(stableBounds, -Math.Max(0F, (downloadStrokeWidth / 2F) - this.ScaleFloat(1F) - downloadOutwardExpansion)));
                RectangleF uploadBounds = GetStableArcBounds(
                    InflateRectangle(
                        stableBounds,
                        -((uploadOffsetDownloadStrokeWidth / 2F) + gapBetweenRings + (uploadStrokeWidth / 2F))));

                this.DrawSegmentedProgressSet(
                    graphics,
                    downloadBounds,
                    downloadStrokeWidth,
                    segmentCount,
                    slotSweep,
                    0F,
                    downloadSegmentSweep,
                    downloadFillRatio,
                    downloadTrackColor,
                    downloadStartColor,
                    downloadEndColor,
                    drawTracks);
                this.DrawSegmentedProgressSet(
                    graphics,
                    uploadBounds,
                    uploadStrokeWidth,
                    segmentCount,
                    slotSweep,
                    slotSweep * 0.5F,
                    uploadSegmentSweep,
                    uploadFillRatio,
                    uploadTrackColor,
                    uploadStartColor,
                    uploadEndColor,
                    drawTracks);

                if (!drawTracks)
                {
                    this.DrawPeakHoldRingMarker(
                        graphics,
                        downloadBounds,
                        downloadStrokeWidth,
                        this.GetPeakHoldFillRatio(true),
                        downloadEndColor,
                        true);
                    this.DrawPeakHoldRingMarker(
                        graphics,
                        uploadBounds,
                        uploadStrokeWidth,
                        this.GetPeakHoldFillRatio(false),
                        uploadEndColor,
                        false);
                }

                return;
            }

            if (!this.IsMiniGraphDisplayMode())
            {
                int segmentCount = this.GetCurrentRingSegmentCount();
                float slotSweep = 360F / segmentCount;
                float gapAngle = Math.Min(slotSweep * 0.48F, this.GetCurrentRingSegmentGapDegrees());
                float downloadSweep = Math.Max(
                    MinimumVisibleSegmentSweepDegrees,
                    slotSweep - gapAngle);
                float uploadSweep = Math.Max(
                    MinimumVisibleSegmentSweepDegrees,
                    gapAngle);
                float uploadOffset = downloadSweep + ((gapAngle - uploadSweep) / 2F);

                this.DrawSegmentedProgressSet(
                    graphics,
                    bounds,
                    strokeWidth,
                    segmentCount,
                    slotSweep,
                    0F,
                    downloadSweep,
                    downloadFillRatio,
                    downloadTrackColor,
                    downloadStartColor,
                    downloadEndColor,
                    drawTracks);
                this.DrawSegmentedProgressSet(
                    graphics,
                    bounds,
                    strokeWidth,
                    segmentCount,
                    slotSweep,
                    uploadOffset,
                    uploadSweep,
                    uploadFillRatio,
                    uploadTrackColor,
                    uploadStartColor,
                    uploadEndColor,
                    drawTracks);
                return;
            }

            int miniGraphSegmentCount = this.GetCurrentRingSegmentCount();
            float miniGraphSlotSweep = 360F / miniGraphSegmentCount;
            float miniGraphSegmentSweep = miniGraphSlotSweep;
            float classicGapBetweenRings = Math.Max(this.ScaleFloat(1.0F), strokeWidth * MiniGraphDualRingInnerGapFactor);
            float classicTotalWeight = MiniGraphDownloadRingWeight + MiniGraphUploadRingWeight;
            float classicUsableBand = Math.Max(2.4F, strokeWidth - classicGapBetweenRings);
            float classicWeightUnit = classicUsableBand / Math.Max(0.1F, classicTotalWeight);
            float classicDownloadStrokeWidth = Math.Max(3.6F, classicWeightUnit * MiniGraphDownloadRingWeight * 2.08F);
            float classicUploadStrokeWidth = Math.Max(1.9F, classicWeightUnit * MiniGraphUploadRingWeight * 0.92F);

            RectangleF classicStableBounds = GetStableArcBounds(bounds);
            RectangleF classicDownloadBounds = GetStableArcBounds(
                InflateRectangle(classicStableBounds, -(classicDownloadStrokeWidth / 2F)));
            RectangleF classicUploadBounds = GetStableArcBounds(
                InflateRectangle(
                    classicStableBounds,
                    -((classicDownloadStrokeWidth / 2F) + classicGapBetweenRings + (classicUploadStrokeWidth / 2F))));

            this.DrawSegmentedProgressSet(
                graphics,
                classicDownloadBounds,
                classicDownloadStrokeWidth,
                miniGraphSegmentCount,
                miniGraphSlotSweep,
                0F,
                miniGraphSegmentSweep,
                downloadFillRatio,
                downloadTrackColor,
                downloadStartColor,
                downloadEndColor,
                drawTracks);
            this.DrawSegmentedProgressSet(
                graphics,
                classicUploadBounds,
                classicUploadStrokeWidth,
                miniGraphSegmentCount,
                miniGraphSlotSweep,
                miniGraphSlotSweep * 0.5F,
                miniGraphSegmentSweep,
                uploadFillRatio,
                uploadTrackColor,
                uploadStartColor,
                uploadEndColor,
                drawTracks);

            if (!drawTracks)
            {
                this.DrawPeakHoldRingMarker(
                    graphics,
                    classicDownloadBounds,
                    classicDownloadStrokeWidth,
                    this.GetPeakHoldFillRatio(true),
                    downloadEndColor,
                    true);
                this.DrawPeakHoldRingMarker(
                    graphics,
                    classicUploadBounds,
                    classicUploadStrokeWidth,
                    this.GetPeakHoldFillRatio(false),
                    uploadEndColor,
                    false);
            }
        }

    }
}
