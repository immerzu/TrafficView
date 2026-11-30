using System;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {
        private static double GetArrowMotionRatio(double fillRatio)
        {
            double clamped = Math.Max(0D, Math.Min(1D, fillRatio));

            if (clamped <= ArrowMotionDeadZoneRatio)
            {
                return 0D;
            }

            double normalized = (clamped - ArrowMotionDeadZoneRatio) /
                Math.Max(0.0001D, ArrowMotionFullRatio - ArrowMotionDeadZoneRatio);
            return SmoothStep(Math.Max(0D, Math.Min(1D, normalized)));
        }

        // Bildet die absolute Uebertragungsgeschwindigkeit logarithmisch auf 0..1 ab.
        // Logarithmisch, weil der sichtbare Bereich von wenigen KB/s bis ueber
        // 50 MB/s reicht; linear waere alles unterhalb einiger MB/s nicht sichtbar.
        private static double GetArrowPulseDriveRatio(double bytesPerSecond)
        {
            double safeBytesPerSecond = Math.Max(0D, bytesPerSecond);
            if (safeBytesPerSecond <= 0D)
            {
                return 0D;
            }

            double numerator = Math.Log(1D + (safeBytesPerSecond / ArrowPulseSpeedReferenceBytesPerSecond));
            double denominator = Math.Log(1D + (ArrowPulseSpeedMaxBytesPerSecond / ArrowPulseSpeedReferenceBytesPerSecond));
            if (denominator <= 0.0001D)
            {
                return 0D;
            }

            return Math.Max(0D, Math.Min(1D, numerator / denominator));
        }

        private double GetDownloadArrowMotionTarget()
        {
            return GetArrowMotionRatio(GetArrowPulseDriveRatio(this.ringDisplayDownloadBytesPerSecond));
        }

        private double GetUploadArrowMotionTarget()
        {
            return GetArrowMotionRatio(GetArrowPulseDriveRatio(this.ringDisplayUploadBytesPerSecond));
        }

        private static double GetArrowPulseFrequency(double motionRatio)
        {
            double clamped = Math.Max(0D, Math.Min(1D, motionRatio));
            double eased = Math.Pow(clamped, ArrowPulseFrequencyExponent);
            return ArrowPulseMinFrequency +
                ((ArrowPulseMaxFrequency - ArrowPulseMinFrequency) * eased);
        }

        private static double SmoothTowards(
            double current,
            double target,
            double elapsedSeconds,
            double timeConstantSeconds)
        {
            if (timeConstantSeconds <= 0.0001D)
            {
                return target;
            }

            double factor = 1D - Math.Exp(-Math.Max(0D, elapsedSeconds) / timeConstantSeconds);
            double next = current + ((target - current) * factor);
            return Math.Abs(next - target) <= 0.0005D ? target : next;
        }

        private static double NormalizeRadians(double radians)
        {
            double twoPi = Math.PI * 2D;
            double normalized = radians % twoPi;
            return normalized < 0D ? normalized + twoPi : normalized;
        }

        // Pulsstaerke und -phase werden pro Frame fortgeschrieben statt aus der
        // Laufzeit neu berechnet. Dadurch bleibt die Phase bei Frequenzwechsel
        // stetig und die Pfeile koennen unabhaengig voneinander pulsieren.
        private void UpdateArrowPulseState(double elapsedSeconds)
        {
            double downloadTarget = this.GetDownloadArrowMotionTarget();
            double uploadTarget = this.GetUploadArrowMotionTarget();

            this.arrowDownloadMotion = SmoothTowards(
                this.arrowDownloadMotion,
                downloadTarget,
                elapsedSeconds,
                downloadTarget >= this.arrowDownloadMotion
                    ? ArrowPulseRiseSmoothingSeconds
                    : ArrowPulseFallSmoothingSeconds);
            this.arrowUploadMotion = SmoothTowards(
                this.arrowUploadMotion,
                uploadTarget,
                elapsedSeconds,
                uploadTarget >= this.arrowUploadMotion
                    ? ArrowPulseRiseSmoothingSeconds
                    : ArrowPulseFallSmoothingSeconds);

            this.arrowDownloadPulsePhase = NormalizeRadians(
                this.arrowDownloadPulsePhase +
                (GetArrowPulseFrequency(this.arrowDownloadMotion) * elapsedSeconds));
            this.arrowUploadPulsePhase = NormalizeRadians(
                this.arrowUploadPulsePhase +
                (GetArrowPulseFrequency(this.arrowUploadMotion) * elapsedSeconds));
        }

        private bool ShouldAnimateCenterArrows()
        {
            // Das Ziel wird mitgeprueft, damit der Timer auch dann startet, wenn
            // die geglaettete Pulsstaerke noch bei null steht.
            return Math.Max(this.arrowDownloadMotion, this.GetDownloadArrowMotionTarget()) > 0.001D ||
                Math.Max(this.arrowUploadMotion, this.GetUploadArrowMotionTarget()) > 0.001D;
        }

        private bool ShouldAnimateVisualEffects()
        {
            double ringNoiseFloorBytesPerSecond = this.GetRingDisplayNoiseFloorBytesPerSecond();
            // Timer bleibt aktiv, bis der Ring-Anzeigewert das Ziel (inkl. 0) exakt
            // erreicht hat (UpdateRingDisplayRate setzt dann exakt target). Eine
            // größere Schwelle würde den letzten Rest einfrieren und beim
            // 1-s-Refresh als Sprung sichtbar machen.
            double ringMotionThreshold = 0.001D;
            double holdMotionThreshold = ringNoiseFloorBytesPerSecond * 0.20D;

            return Math.Abs(this.ringDisplayDownloadBytesPerSecond - this.latestDownloadBytesPerSecond) > ringMotionThreshold ||
                Math.Abs(this.ringDisplayUploadBytesPerSecond - this.latestUploadBytesPerSecond) > ringMotionThreshold ||
                this.peakHoldDownloadBytesPerSecond > this.displayedDownloadBytesPerSecond + holdMotionThreshold ||
                this.peakHoldUploadBytesPerSecond > this.displayedUploadBytesPerSecond + holdMotionThreshold ||
                this.ShouldAnimateActivityBorder() ||
                this.ShouldAnimateMeterGloss();
        }

        private bool ShouldAnimateActivityBorder()
        {
            return this.GetActivityBorderIntensity() > ActivityBorderAnimationThresholdRatio;
        }

        private bool ShouldAnimateMeterGloss()
        {
            return this.settings.RotatingMeterGlossEnabled &&
                (this.GetCurrentDownloadFillRatio() > MeterGlossAnimationThresholdRatio ||
                 this.GetCurrentUploadFillRatio() > MeterGlossAnimationThresholdRatio);
        }

        private void UpdatePeakHoldRates(double downloadBytesPerSecond, double uploadBytesPerSecond, DateTime nowUtc)
        {
            double safeDownloadBytesPerSecond = Math.Max(0D, downloadBytesPerSecond);
            double safeUploadBytesPerSecond = Math.Max(0D, uploadBytesPerSecond);

            if (safeDownloadBytesPerSecond >= this.peakHoldDownloadBytesPerSecond)
            {
                this.peakHoldDownloadBytesPerSecond = safeDownloadBytesPerSecond;
                this.peakHoldDownloadCapturedUtc = nowUtc;
            }

            if (safeUploadBytesPerSecond >= this.peakHoldUploadBytesPerSecond)
            {
                this.peakHoldUploadBytesPerSecond = safeUploadBytesPerSecond;
                this.peakHoldUploadCapturedUtc = nowUtc;
            }
        }

        private void AdvanceVisualAnimations()
        {
            DateTime nowUtc = DateTime.UtcNow;
            double elapsedSeconds = this.lastAnimationAdvanceUtc == DateTime.MinValue
                ? Math.Max(0.001D, this.animationTimer.Interval / 1000D)
                : Math.Max(0.001D, (nowUtc - this.lastAnimationAdvanceUtc).TotalSeconds);

            // Nach Hide, Standby oder einem langen Aussetzer nicht in einem Sprung
            // aufholen: pro Frame hoechstens ein Viertelsekunden-Schritt.
            elapsedSeconds = Math.Min(elapsedSeconds, 0.25D);
            this.animationElapsedSeconds += elapsedSeconds;
            this.lastAnimationAdvanceUtc = nowUtc;

            this.UpdateRingDisplayRates(this.latestDownloadBytesPerSecond, this.latestUploadBytesPerSecond);
            this.UpdateArrowPulseState(elapsedSeconds);
            this.DecayPeakHoldRates(nowUtc, elapsedSeconds);
            this.AdvanceMeterGlossRotation(elapsedSeconds);
            this.AdvanceActivityBorderRotation(elapsedSeconds);
            this.UpdateAnimationTimerState();
        }

        private void AdvanceActivityBorderRotation(double elapsedSeconds)
        {
            double intensity = this.GetActivityBorderIntensity();
            double fadeRatio = GetActivityBorderFadeRatio(intensity);
            if (fadeRatio <= 0D)
            {
                return;
            }

            double direction = this.GetActivityBorderDirection();
            double degreesPerSecond = (ActivityBorderBaseRotationDegreesPerSecond +
                (SmoothStep(intensity) * (ActivityBorderMaxRotationDegreesPerSecond - ActivityBorderBaseRotationDegreesPerSecond))) *
                fadeRatio;
            this.activityBorderRotationDegrees += direction * degreesPerSecond * elapsedSeconds;
            this.activityBorderRotationDegrees = NormalizeDegrees(this.activityBorderRotationDegrees);
        }

        private void AdvanceMeterGlossRotation(double elapsedSeconds)
        {
            if (!this.settings.RotatingMeterGlossEnabled)
            {
                return;
            }

            double downloadInfluence = this.GetVisualizedFillRatioForCurrentDownload();
            double uploadInfluence = this.GetVisualizedFillRatioForCurrentUpload();
            double netInfluence = downloadInfluence - uploadInfluence;
            if (Math.Abs(netInfluence) <= 0.0001D)
            {
                return;
            }

            double degreesPerSecond = netInfluence >= 0D
                ? MeterGlossClockwiseMaxRotationDegreesPerSecond
                : MeterGlossCounterClockwiseMaxRotationDegreesPerSecond;
            this.meterGlossRotationDegrees += netInfluence * degreesPerSecond * elapsedSeconds;
            this.meterGlossRotationDegrees = NormalizeDegrees(this.meterGlossRotationDegrees);
        }

        private void DecayPeakHoldRates(DateTime nowUtc, double elapsedSeconds)
        {
            this.peakHoldDownloadBytesPerSecond = this.DecayPeakHoldRate(
                this.peakHoldDownloadBytesPerSecond,
                this.displayedDownloadBytesPerSecond,
                this.peakHoldDownloadCapturedUtc,
                nowUtc,
                elapsedSeconds);
            this.peakHoldUploadBytesPerSecond = this.DecayPeakHoldRate(
                this.peakHoldUploadBytesPerSecond,
                this.displayedUploadBytesPerSecond,
                this.peakHoldUploadCapturedUtc,
                nowUtc,
                elapsedSeconds);
        }

        private double DecayPeakHoldRate(
            double currentPeakHoldBytesPerSecond,
            double baselineBytesPerSecond,
            DateTime capturedUtc,
            DateTime nowUtc,
            double elapsedSeconds)
        {
            double safePeakHoldBytesPerSecond = Math.Max(0D, currentPeakHoldBytesPerSecond);
            double safeBaselineBytesPerSecond = Math.Max(0D, baselineBytesPerSecond);
            if (safePeakHoldBytesPerSecond <= safeBaselineBytesPerSecond)
            {
                return safeBaselineBytesPerSecond;
            }

            if (capturedUtc != DateTime.MinValue &&
                (nowUtc - capturedUtc).TotalSeconds <= PeakHoldReleaseDelaySeconds)
            {
                return safePeakHoldBytesPerSecond;
            }

            double decayAmount = Math.Max(
                this.GetRingDisplayNoiseFloorBytesPerSecond(),
                safePeakHoldBytesPerSecond * PeakHoldDecayPerSecond * elapsedSeconds);
            return Math.Max(safeBaselineBytesPerSecond, safePeakHoldBytesPerSecond - decayAmount);
        }

        private void UpdateAnimationTimerState()
        {
            if (this.animationTimer == null)
            {
                return;
            }

            bool shouldAnimate = this.Visible &&
                (this.ShouldAnimateCenterArrows() || this.ShouldAnimateVisualEffects());
            if (this.animationTimer.Enabled == shouldAnimate)
            {
                return;
            }

            this.animationTimer.Enabled = shouldAnimate;
            this.lastRenderedAnimationFrame = -1;
        }

        private int GetAnimationFrameIndex()
        {
            if (!this.ShouldAnimateCenterArrows() && !this.ShouldAnimateVisualEffects())
            {
                return 0;
            }

            int interval = Math.Max(1, this.animationTimer != null ? this.animationTimer.Interval : 180);
            double milliseconds = DateTime.UtcNow.TimeOfDay.TotalMilliseconds;
            return (int)Math.Floor(milliseconds / interval);
        }

        private static bool AreNearlyEqual(double left, double right)
        {
            if (double.IsNaN(left) && double.IsNaN(right))
            {
                return true;
            }

            return Math.Abs(left - right) < 0.0001D;
        }
    }
}
