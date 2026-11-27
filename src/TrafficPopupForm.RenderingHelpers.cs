using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {

        private static Pen CreateRingPen(Color color, float width, bool roundedCaps)
        {
            Pen pen = new Pen(color, width);
            pen.Alignment = PenAlignment.Center;
            pen.LineJoin = LineJoin.Round;
            pen.StartCap = roundedCaps ? LineCap.Round : LineCap.Flat;
            pen.EndCap = roundedCaps ? LineCap.Round : LineCap.Flat;
            return pen;
        }

        /// <summary>
        /// Normalisiert einen Winkel auf 0..360 Grad (DUP-044).
        /// </summary>
        private const float SharedRingWidthBase = 6.2F;
        private const float SharedRingInsetBase = 2.3F;
        private const float SharedRingInsetMiniSoftBase = 4.6F;

        /// <summary>
        /// Gemeinsame Ringbreite fuer statisches und dynamisches Rendering (DUP-036).
        /// </summary>
        private float GetSharedRingWidth()
        {
            return Math.Max(2F, this.ScaleFloat(SharedRingWidthBase));
        }

        /// <summary>
        /// Gemeinsamer Mittelpunkts-Einsatz; MiniSoft braucht den groesseren Wert.
        /// </summary>
        private float GetSharedRingCenterInset()
        {
            float insetBase = this.IsMiniSoftLikeDisplayMode()
                ? SharedRingInsetMiniSoftBase
                : SharedRingInsetBase;
            return Math.Max(1F, this.ScaleFloat(insetBase));
        }

        /// <summary>
        /// Relative Helligkeit nach Rec.709 (DUP-043).
        /// </summary>
        private static double GetRelativeLuminance(int red, int green, int blue)
        {
            return ((red * 0.2126D) + (green * 0.7152D) + (blue * 0.0722D)) / 255D;
        }

        private static double NormalizeDegrees(double value)
        {
            while (value >= 360D)
            {
                value -= 360D;
            }

            while (value < 0D)
            {
                value += 360D;
            }

            return value;
        }

        private static RectangleF GetStableArcBounds(RectangleF bounds)
        {
            // Rohwerte zuerst pruefen: AlignToHalfPixel ersetzt NaN bereits durch 0, eine
            // spaetere Pruefung wuerde den Fehlerfall also nicht mehr erkennen.
            if (IsInvalidCoordinate(bounds.Left) || IsInvalidCoordinate(bounds.Top) ||
                IsInvalidCoordinate(bounds.Right) || IsInvalidCoordinate(bounds.Bottom))
            {
                return RectangleF.Empty;
            }

            float left = AlignToHalfPixel(bounds.Left);
            float top = AlignToHalfPixel(bounds.Top);
            float right = AlignToHalfPixel(bounds.Right);
            float bottom = AlignToHalfPixel(bounds.Bottom);
            if (IsInvalidCoordinate(left) || IsInvalidCoordinate(top) ||
                IsInvalidCoordinate(right) || IsInvalidCoordinate(bottom))
            {
                return RectangleF.Empty;
            }

            return new RectangleF(
                left,
                top,
                Math.Max(1F, right - left),
                Math.Max(1F, bottom - top));
        }

        private static bool IsInvalidCoordinate(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value);
        }

        private static float NormalizeArcAngle(float angle)
        {
            if (IsInvalidCoordinate(angle))
            {
                return 0F;
            }

            return (float)(Math.Round(angle * 4F, MidpointRounding.AwayFromZero) / 4D);
        }

        private static float NormalizeArcSweepAngle(float sweepAngle)
        {
            if (IsInvalidCoordinate(sweepAngle))
            {
                return 0.5F;
            }

            return Math.Max(0.5F, (float)(Math.Round(sweepAngle * 4F, MidpointRounding.AwayFromZero) / 4D));
        }

        private static float AlignToHalfPixel(float value)
        {
            if (IsInvalidCoordinate(value))
            {
                return 0F;
            }

            return (float)(Math.Round(value * 2F, MidpointRounding.AwayFromZero) / 2D);
        }

        private static float NormalizeStrokeWidth(float value)
        {
            if (IsInvalidCoordinate(value))
            {
                return 0.5F;
            }

            return Math.Max(0.5F, AlignToHalfPixel(value));
        }

        private static RectangleF GetStableTextBounds(Rectangle bounds)
        {
            return new RectangleF(
                AlignToHalfPixel(bounds.Left),
                AlignToHalfPixel(bounds.Top),
                Math.Max(1F, bounds.Width),
                Math.Max(1F, bounds.Height));
        }

        private static PointF GetStableArrowCenter(PointF center)
        {
            return new PointF(
                AlignToHalfPixel(center.X),
                AlignToHalfPixel(center.Y));
        }

        private static float NormalizeArrowDimension(float value)
        {
            return Math.Max(1F, AlignToHalfPixel(value));
        }

        private static PointF CreateAlignedPoint(float x, float y)
        {
            return new PointF(
                AlignToHalfPixel(x),
                AlignToHalfPixel(y));
        }

        private static RectangleF OffsetRectangle(RectangleF bounds, float offsetX, float offsetY)
        {
            return new RectangleF(
                bounds.Left + offsetX,
                bounds.Top + offsetY,
                bounds.Width,
                bounds.Height);
        }

        private void DrawPanelSeparator(
            Graphics graphics,
            int separatorInset,
            int separatorY,
            int separatorEndX,
            byte backgroundAlpha)
        {
            float startX = AlignToHalfPixel(separatorInset);
            float endX = AlignToHalfPixel(Math.Max(separatorInset, separatorEndX));
            float lineY = AlignToHalfPixel(separatorY);
            float accentWidth = Math.Max(1F, this.ScaleFloat(1F));
            float transitionOffset = Math.Max(1F, this.ScaleFloat(1F));
            Color panelBackgroundColor = this.GetPanelBackgroundBaseColor();
            Color panelDividerColor = this.GetPanelDividerBaseColor();

            using (Pen transitionPen = new Pen(
                ApplyAlpha(GetInterpolatedColor(panelBackgroundColor, panelDividerColor, 0.20D), Math.Min(backgroundAlpha, (byte)52)),
                accentWidth))
            using (Pen separatorPen = new Pen(
                ApplyAlpha(GetInterpolatedColor(panelDividerColor, panelBackgroundColor, 0.14D), Math.Min(backgroundAlpha, (byte)88)),
                accentWidth))
            {
                transitionPen.StartCap = LineCap.Flat;
                transitionPen.EndCap = LineCap.Flat;
                separatorPen.StartCap = LineCap.Flat;
                separatorPen.EndCap = LineCap.Flat;

                graphics.DrawLine(transitionPen, startX, lineY - transitionOffset, endX, lineY - transitionOffset);
                graphics.DrawLine(separatorPen, startX, lineY, endX, lineY);
                graphics.DrawLine(transitionPen, startX, lineY + transitionOffset, endX, lineY + transitionOffset);
            }
        }

        private static double SmoothStep(double value)
        {
            double clamped = Math.Max(0D, Math.Min(1D, value));
            return clamped * clamped * (3D - (2D * clamped));
        }

        private static Color ApplyAlpha(Color color, byte alpha)
        {
            int effectiveAlpha = (color.A * alpha) / 255;
            return Color.FromArgb(effectiveAlpha, color.R, color.G, color.B);
        }

        private static Color GetInterpolatedColor(Color fromColor, Color toColor, double ratio)
        {
            double clamped = Math.Max(0D, Math.Min(1D, ratio));
            int a = InterpolateChannel(fromColor.A, toColor.A, clamped);
            int r = InterpolateChannel(fromColor.R, toColor.R, clamped);
            int g = InterpolateChannel(fromColor.G, toColor.G, clamped);
            int b = InterpolateChannel(fromColor.B, toColor.B, clamped);
            return Color.FromArgb(a, r, g, b);
        }

        private static int InterpolateChannel(int fromValue, int toValue, double ratio)
        {
            return (int)Math.Round(fromValue + ((toValue - fromValue) * ratio), MidpointRounding.AwayFromZero);
        }

        private static RectangleF InflateRectangle(RectangleF bounds, float amount)
        {
            float width = bounds.Width + (amount * 2F);
            float height = bounds.Height + (amount * 2F);
            float left = bounds.Left - amount;
            float top = bounds.Top - amount;

            // Wird die Groesse geklemmt, muss der Ursprung mitwandern, sonst ist das
            // Rechteck nicht mehr um den Ausgangspunkt zentriert.
            if (width < 1F)
            {
                left += (width - 1F) / 2F;
                width = 1F;
            }

            if (height < 1F)
            {
                top += (height - 1F) / 2F;
                height = 1F;
            }

            return new RectangleF(left, top, width, height);
        }

        private static ImageAttributes CreateAlphaImageAttributes(byte alpha)
        {
            ImageAttributes imageAttributes = new ImageAttributes();
            ColorMatrix colorMatrix = new ColorMatrix();
            colorMatrix.Matrix33 = alpha / 255F;
            imageAttributes.SetColorMatrix(colorMatrix, ColorMatrixFlag.Default, ColorAdjustType.Bitmap);
            return imageAttributes;
        }

        private static Bitmap CreateSelectiveTransparencyBitmap(Bitmap sourceBitmap, byte baseAlpha)
        {
            if (sourceBitmap == null)
            {
                return null;
            }

            Bitmap adjustedBitmap = new Bitmap(sourceBitmap.Width, sourceBitmap.Height, PixelFormat.Format32bppArgb);
            if (baseAlpha >= 255)
            {
                using (Graphics graphics = Graphics.FromImage(adjustedBitmap))
                {
                    graphics.DrawImageUnscaled(sourceBitmap, 0, 0);
                }

                return adjustedBitmap;
            }

            double baseAlphaRatio = baseAlpha / 255D;

            BitmapData sourceData = sourceBitmap.LockBits(
                new Rectangle(0, 0, sourceBitmap.Width, sourceBitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                BitmapData targetData = adjustedBitmap.LockBits(
                    new Rectangle(0, 0, adjustedBitmap.Width, adjustedBitmap.Height),
                    ImageLockMode.WriteOnly,
                    PixelFormat.Format32bppArgb);
                try
                {
                    int sourceStride = Math.Abs(sourceData.Stride);
                    int targetStride = Math.Abs(targetData.Stride);
                    byte[] sourcePixels = new byte[sourceStride * sourceBitmap.Height];
                    byte[] targetPixels = new byte[targetStride * adjustedBitmap.Height];
                    Marshal.Copy(sourceData.Scan0, sourcePixels, 0, sourcePixels.Length);

                    for (int y = 0; y < sourceBitmap.Height; y++)
                    {
                        int sourceRow = sourceData.Stride >= 0 ? y : (sourceBitmap.Height - 1 - y);
                        int targetRow = targetData.Stride >= 0 ? y : (adjustedBitmap.Height - 1 - y);
                        for (int x = 0; x < sourceBitmap.Width; x++)
                        {
                            int sourceOffset = (sourceRow * sourceStride) + (x * 4);
                            int targetOffset = (targetRow * targetStride) + (x * 4);

                            byte blue = sourcePixels[sourceOffset];
                            byte green = sourcePixels[sourceOffset + 1];
                            byte red = sourcePixels[sourceOffset + 2];
                            byte alpha = sourcePixels[sourceOffset + 3];

                            if (alpha <= 0)
                            {
                                targetPixels[targetOffset] = 0;
                                targetPixels[targetOffset + 1] = 0;
                                targetPixels[targetOffset + 2] = 0;
                                targetPixels[targetOffset + 3] = 0;
                                continue;
                            }

                            double luminance = GetRelativeLuminance(red, green, blue);
                            int maxChannel = Math.Max(red, Math.Max(green, blue));
                            int minChannel = Math.Min(red, Math.Min(green, blue));
                            double saturation = maxChannel <= 0
                                ? 0D
                                : (maxChannel - minChannel) / (double)maxChannel;

                            double highlightWeight = Clamp01((luminance - 0.22D) / 0.78D);
                            double accentWeight = Clamp01((saturation - 0.45D) / 0.55D) * 0.45D;
                            double preserveWeight = Clamp01(Math.Max(highlightWeight, accentWeight));
                            double effectiveAlphaRatio = baseAlphaRatio + ((1D - baseAlphaRatio) * preserveWeight);
                            int effectiveAlpha = (int)Math.Round(alpha * effectiveAlphaRatio);

                            targetPixels[targetOffset] = blue;
                            targetPixels[targetOffset + 1] = green;
                            targetPixels[targetOffset + 2] = red;
                            targetPixels[targetOffset + 3] = (byte)Math.Max(0, Math.Min(255, effectiveAlpha));
                        }
                    }

                    Marshal.Copy(targetPixels, 0, targetData.Scan0, targetPixels.Length);
                }
                finally
                {
                    adjustedBitmap.UnlockBits(targetData);
                }
            }
            finally
            {
                sourceBitmap.UnlockBits(sourceData);
            }

            return adjustedBitmap;
        }

        private static double Clamp01(double value)
        {
            return MathHelpers.Clamp01(value);
        }
    }
}




