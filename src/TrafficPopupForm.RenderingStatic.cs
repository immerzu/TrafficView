using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {
        private void RenderStaticPopupSurface(Graphics graphics)
        {
            if (!this.ShouldDrawStaticBackgroundLayer())
            {
                return;
            }

            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.CompositingQuality = CompositingQuality.HighQuality;

            byte backgroundAlpha = this.GetStaticPanelBackgroundAlpha();
            bool separateLightTaskbarTextPlate = this.IsTaskbarIntegrationActive() && this.IsLightTaskbarSurface();
            if (this.IsTaskbarIntegrationActive() &&
                (backgroundAlpha < byte.MaxValue || separateLightTaskbarTextPlate))
            {
                // Die einstellbare Hintergrundtransparenz wirkt im Taskleistenmodus als
                // Gesamtdeckkraft auf die Hintergrundebene. Deren gestalterische
                // Teiltransparenzen (Verlauf, Lichtplatte, Skin-Kanten) bleiben dabei
                // relativ erhalten; Kreis und Kreismitte werden danach deckend gezeichnet.
                // Die dunkle Textplatte heller Taskleisten liegt als separate, klare
                // Anzeigeflaeche darueber (auch bei 0 %, damit sie nicht vom Randverlauf
                // oder einem hellen Hilfspanel ueberzogen wird).
                this.RenderScaledTaskbarBackgroundLayer(graphics, backgroundAlpha);
            }
            else
            {
                this.RenderStaticPanelBackground(graphics, backgroundAlpha);
            }

            this.RenderStaticMeterBase(graphics);
            this.MarkTaskbarBackgroundRendered();
        }

        private void RenderScaledTaskbarBackgroundLayer(Graphics graphics, byte backgroundAlpha)
        {
            int width = Math.Max(1, this.Width);
            int height = Math.Max(1, this.Height);
            // Die dunkle Textplatte heller Taskleisten ist eine Lesbarkeitsflaeche und wird
            // getrennt von der einstellbaren Paneltransparenz gehalten. Sonst wuerde die
            // linke Werteansicht bei 25/50/75 % zu stark auswaschen. Der Bereich rund um
            // das Rundinstrument bleibt vollstaendig Teil der skalierten Hintergrundebene.
            bool keepTextPlateOnTop = this.IsLightTaskbarSurface();
            using (Bitmap backgroundLayer = new Bitmap(width, height, PixelFormat.Format32bppArgb))
            {
                using (Graphics layerGraphics = Graphics.FromImage(backgroundLayer))
                {
                    layerGraphics.Clear(Color.Transparent);
                    this.RenderStaticPanelBackground(layerGraphics, byte.MaxValue, !keepTextPlateOnTop);
                }

                using (ImageAttributes attributes = CreateAlphaImageAttributes(backgroundAlpha))
                {
                    graphics.DrawImage(
                        backgroundLayer,
                        new Rectangle(0, 0, width, height),
                        0,
                        0,
                        width,
                        height,
                        GraphicsUnit.Pixel,
                        attributes);
                }
            }

            if (keepTextPlateOnTop)
            {
                Rectangle meterBounds = this.IsRightSectionVisible()
                    ? this.GetDownloadMeterBounds()
                    : Rectangle.Empty;
                this.DrawTaskbarIntegratedInfoOpacityPlate(graphics, meterBounds);
            }
        }

        private void RenderStaticPanelBackground(Graphics graphics, byte backgroundAlpha, bool drawTaskbarInfoPlate = true)
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.CompositingQuality = CompositingQuality.HighQuality;

            int outerInset = this.ScaleValue(this.GetPanelOuterInset());
            int separatorY = this.ScaleOffset(BaseSeparatorY);
            int separatorInset = this.ScaleValue(BaseSeparatorInset);
            int cornerRadius = this.ScaleValue(BaseWindowCornerRadius);
            float strokeWidth = Math.Max(1F, this.ScaleFloat(1F));
            Color panelBackgroundColor = this.GetPanelBackgroundBaseColor();
            Color panelBorderColor = this.GetPanelBorderBaseColor();

            float strokeInset = strokeWidth / 2F;
            RectangleF outerBounds = new RectangleF(
                strokeInset,
                strokeInset,
                Math.Max(1F, this.Width - strokeWidth),
                Math.Max(1F, this.Height - strokeWidth));
            RectangleF innerBounds = new RectangleF(
                outerInset + strokeInset,
                outerInset + strokeInset,
                Math.Max(1F, this.Width - (outerInset * 2F) - strokeWidth),
                Math.Max(1F, this.Height - (outerInset * 2F) - strokeWidth));
            bool drawRightSection = this.IsRightSectionVisible();
            Rectangle meterBounds = drawRightSection
                ? this.GetDownloadMeterBounds()
                : Rectangle.Empty;

            if (!this.TryDrawPanelBackgroundAsset(graphics, backgroundAlpha))
            {
                using (GraphicsPath outerFillPath = CreateRoundedPath(outerBounds, cornerRadius))
                using (GraphicsPath innerFillPath = CreateRoundedPath(innerBounds, Math.Max(2F, cornerRadius - outerInset)))
                using (GraphicsPath outerStrokePath = CreateRoundedPath(outerBounds, cornerRadius))
                using (GraphicsPath innerStrokePath = CreateRoundedPath(
                    innerBounds,
                    Math.Max(2F, cornerRadius - outerInset)))
                using (SolidBrush borderBrush = new SolidBrush(ApplyAlpha(panelBorderColor, backgroundAlpha)))
                using (SolidBrush fillBrush = new SolidBrush(ApplyAlpha(panelBackgroundColor, backgroundAlpha)))
                using (Pen outerPen = new Pen(ApplyAlpha(EdgeSmoothingColor, backgroundAlpha), strokeWidth))
                using (Pen innerPen = new Pen(ApplyAlpha(Color.FromArgb(60, 86, 144), backgroundAlpha), strokeWidth))
                {
                    outerPen.LineJoin = LineJoin.Round;
                    innerPen.LineJoin = LineJoin.Round;
                    graphics.FillPath(borderBrush, outerFillPath);
                    graphics.FillPath(fillBrush, innerFillPath);
                    this.DrawPanelDepthSurface(
                        graphics,
                        innerBounds,
                        Math.Max(2F, cornerRadius - outerInset),
                        backgroundAlpha);
                    graphics.DrawPath(outerPen, outerStrokePath);
                    graphics.DrawPath(innerPen, innerStrokePath);
                }
            }

            byte overlayAlpha = this.GetTaskbarBackgroundOverlayAlpha();
            if (overlayAlpha > 0)
            {
                using (GraphicsPath tintPath = CreateRoundedPath(innerBounds, Math.Max(2F, cornerRadius - outerInset)))
                using (SolidBrush tintBrush = new SolidBrush(ApplyAlpha(panelBackgroundColor, overlayAlpha)))
                {
                    graphics.FillPath(tintBrush, tintPath);
                }
            }

            if (this.IsGlassPanelSkinEnabled())
            {
                this.DrawPanelGlassSurface(
                    graphics,
                    innerBounds,
                    Math.Max(2F, cornerRadius - outerInset),
                    backgroundAlpha);
            }

            if (this.IsTaskbarIntegrationActive())
            {
                this.DrawTaskbarIntegratedInnerOpacityBoost(
                    graphics,
                    innerBounds,
                    Math.Max(2F, cornerRadius - outerInset),
                    drawRightSection);
                if (drawTaskbarInfoPlate)
                {
                    this.DrawTaskbarIntegratedInfoOpacityPlate(graphics, meterBounds);
                }
            }

            if (this.IsTaskbarIntegrationActive())
            {
                RectangleF fullPanelBounds = new RectangleF(0F, 0F, this.Width, this.Height);
                this.DrawTaskbarIntegratedPanelEdgeGradient(
                    graphics,
                    fullPanelBounds,
                    cornerRadius,
                    backgroundAlpha);
            }

            if (this.IsBothSectionsVisible())
            {
                this.DrawPanelSeparator(
                    graphics,
                    separatorInset,
                    separatorY,
                    Math.Max(separatorInset, meterBounds.Left - this.ScaleValue(5)),
                    backgroundAlpha);
            }
        }

        private void RenderStaticMeterBase(Graphics graphics)
        {
            if (!this.IsRightSectionVisible())
            {
                return;
            }

            float strokeWidth = Math.Max(1F, this.ScaleFloat(1F));
            float sharedRingWidth = this.GetSharedRingWidth();
            float centerInset = this.GetSharedRingCenterInset();
            Rectangle meterBounds = this.GetDownloadMeterBounds();
            RectangleF sharedRingBounds = this.CreateInsetBounds(meterBounds, sharedRingWidth / 2F);
            RectangleF centerBounds = this.CreateInsetBounds(meterBounds, sharedRingWidth + centerInset);

            using (SolidBrush meterCenterBrush = new SolidBrush(this.GetMeterCenterBaseColor()))
            using (Pen meterCenterPen = new Pen(MeterCenterBorderColor, strokeWidth))
            {
                this.DrawInterleavedTrafficRing(
                    graphics,
                    sharedRingBounds,
                    sharedRingWidth,
                    0D,
                    0D,
                    this.GetMeterTrackBaseColor(),
                    this.GetMeterTrackInnerBaseColor(),
                    this.GetDownloadRingLowBaseColor(),
                    this.GetDownloadRingLowBaseColor(),
                    this.GetUploadRingLowBaseColor(),
                    this.GetUploadRingLowBaseColor(),
                    true);

                graphics.FillEllipse(meterCenterBrush, centerBounds);
                this.DrawMeterCenterDepth(graphics, centerBounds);
                graphics.DrawEllipse(meterCenterPen, centerBounds);
            }
        }
    }
}
