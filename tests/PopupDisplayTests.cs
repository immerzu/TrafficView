using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Regressionstests fuer die Anzeige-Korrekturen (TV-UI-FIX-002/003):
    /// - Geschwindigkeiten werden in allen fuenf Anzeigemodi und Groessen vollstaendig
    ///   ohne Auslassungspunkte dargestellt und ueberlappen den Kreis nicht.
    /// - Die Taskleisten-Deckkraft folgt dem Transparenzregler ueber 0..100 % ohne
    ///   feste Obergrenze; gestalterische Transparenzen und der Kreis bleiben erhalten.
    /// - Textfarben bleiben die urspruenglichen leuchtenden Signalfarben; auf hellen
    ///   Taskleisten traegt eine dunkle Glasplatte im Textbereich den Kontrast.
    /// - Alle fuenf Anzeigemodi rendern desktop- und taskleistenintegriert fehlerfrei.
    /// </summary>
    internal static class PopupDisplayTests
    {
        private const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags StaticFlags = BindingFlags.NonPublic | BindingFlags.Static;
        private static int failures;
        private static int checks;

        private static readonly PopupDisplayMode[] AllModes = new PopupDisplayMode[]
        {
            PopupDisplayMode.Standard,
            PopupDisplayMode.Simple,
            PopupDisplayMode.SimpleBlue,
            PopupDisplayMode.MiniGraph,
            PopupDisplayMode.MiniSoft
        };

        private static readonly string[] SpeedStrings = new string[]
        {
            "0 B/s",
            "999 B/s",
            "1023 B/s",
            "1,0 KB/s",
            "9,8 MB/s",
            "64,3 KB/s",
            "99,9 KB/s",
            "153 MB/s",
            "999 KB/s",
            "1023 KB/s",
            "1023 MB/s",
            "1023 GB/s"
        };

        private static readonly int[] Transparencies = new int[] { 0, 25, 50, 75, 100 };

        [STAThread]
        private static int Main()
        {
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
                Thread.CurrentThread.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
                Application.EnableVisualStyles();
                TestSpeedTextFitsWithoutEllipsis();
                TestBackgroundOpacityRangeWithoutCap();
                TestRenderedBackgroundOpacityAndPreservedDesignTransparency();
                TestTaskbarSignalColorsAndTextPlate();
                TestTaskbarThemeRefreshAndSamplingFallback();
                TestSharedMenuDismissAndPlacementPolicy();
                TestAllDisplayModesRender();
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL  unerwartete Ausnahme: " + ex);
            }

            Console.WriteLine(string.Format(
                "{0} Pruefungen, {1} Fehler. {2}",
                checks,
                failures,
                failures == 0 ? "Popup display tests passed." : "Popup display tests FAILED."));
            return failures == 0 ? 0 : 1;
        }

        // ---------------------------------------------------------------------
        // A. Textbreite und Schriftanpassung
        // ---------------------------------------------------------------------
        private static void TestSpeedTextFitsWithoutEllipsis()
        {
            Console.WriteLine();
            Console.WriteLine("== Textbreite / Schriftanpassung ==");
            int[] scales = new int[] { 90, 100, 110, 125, 150 };
            int[] dpis = new int[] { 96, 120, 144 };
            float smallestFontSize = float.MaxValue;
            string smallestDescription = string.Empty;

            using (Bitmap measurementBitmap = new Bitmap(8, 8))
            using (Graphics graphics = Graphics.FromImage(measurementBitmap))
            {
                foreach (PopupDisplayMode mode in AllModes)
                {
                    for (int taskbarIndex = 0; taskbarIndex < 2; taskbarIndex++)
                    {
                        bool taskbar = taskbarIndex == 1;
                        foreach (int scale in scales)
                        {
                            foreach (int dpi in dpis)
                            {
                                // Matrix bewusst kompakt: alle Modi x Skalierungen bei DPI 96,
                                // zusaetzlich hoehere DPI bei 100/125 %.
                                if (dpi != 96 && scale != 100 && scale != 125)
                                {
                                    continue;
                                }

                                Color taskbarColor = Color.FromArgb(243, 243, 243);
                                using (TrafficPopupForm form = CreateForm(mode, 0, taskbar, taskbarColor, scale, dpi))
                                {
                                    AssertTrue(
                                        !(bool)InvokeInstance(form, "ShouldAllowPrimaryValueEllipsis", graphics, "64,3 KB/s", GetField(form, "valueFont"), GetLabel(form, "downloadValueLabel").Bounds),
                                        string.Format("Ellipsis muss fuer Geschwindigkeitswerte deaktiviert sein ({0}, Taskbar={1}, {2}%, DPI {3}).", mode, taskbar, scale, dpi));

                                    string[] labelFields = new string[] { "downloadValueLabel", "uploadValueLabel" };
                                    for (int labelIndex = 0; labelIndex < labelFields.Length; labelIndex++)
                                    {
                                        Label label = GetLabel(form, labelFields[labelIndex]);
                                        Rectangle drawBounds = (Rectangle)InvokeInstance(form, "GetPrimaryValueDrawBounds", label.Bounds);
                                        RectangleF stableBounds = (RectangleF)typeof(TrafficPopupForm)
                                            .GetMethod("GetStableTextBounds", StaticFlags)
                                            .Invoke(null, new object[] { drawBounds });
                                        float padding = (float)typeof(TrafficPopupForm)
                                            .GetMethod("ScaleFloat", Inst)
                                            .Invoke(form, new object[] { 0.6F });
                                        float availableWidth = Math.Max(1F, stableBounds.Width - padding);

                                        // Der Wertbereich darf den Kreis nicht ueberlappen.
                                        Rectangle meterBounds = (Rectangle)typeof(TrafficPopupForm)
                                            .GetMethod("GetDownloadMeterBounds", Inst)
                                            .Invoke(form, null);
                                        AssertTrue(
                                            drawBounds.Right <= meterBounds.Left,
                                            string.Format("Wertbereich ueberlappt den Kreis ({0}, {1}, Taskbar={2}, {3}%, DPI {4}): right={5}, meterLeft={6}.", mode, labelFields[labelIndex], taskbar, scale, dpi, drawBounds.Right, meterBounds.Left));

                                        Font valueFont = (Font)GetField(form, "valueFont");
                                        foreach (string speedText in SpeedStrings)
                                        {
                                            object[] arguments = new object[] { graphics, speedText, valueFont, stableBounds, true, false };
                                            MethodInfo fitMethod = typeof(TrafficPopupForm).GetMethod("GetTrafficTextFontForBounds", Inst);
                                            Font drawingFont = (Font)fitMethod.Invoke(form, arguments);
                                            bool disposeDrawingFont = (bool)arguments[5];
                                            try
                                            {
                                                SizeF measured = graphics.MeasureString(
                                                    speedText,
                                                    drawingFont,
                                                    new SizeF(1000F, Math.Max(1F, stableBounds.Height)),
                                                    (StringFormat)typeof(TrafficPopupForm).GetField("TrafficTextStringFormat", StaticFlags).GetValue(null));
                                                checks++;
                                                if (measured.Width > availableWidth + 0.05F)
                                                {
                                                    failures++;
                                                    Console.WriteLine(string.Format(
                                                        "FAIL  '{0}' passt nicht ({1}, {2}, Taskbar={3}, {4}%, DPI {5}): Breite {6:0.00} > verfuegbar {7:0.00}, Font {8:0.00}px.",
                                                        speedText, mode, labelFields[labelIndex], taskbar, scale, dpi, measured.Width, availableWidth, drawingFont.Size));
                                                }

                                                if (drawingFont.Size < smallestFontSize)
                                                {
                                                    smallestFontSize = drawingFont.Size;
                                                    smallestDescription = string.Format("{0} / {1} / Taskbar={2} / {3}% / DPI {4} / '{5}'", mode, labelFields[labelIndex], taskbar, scale, dpi, speedText);
                                                }
                                            }
                                            finally
                                            {
                                                if (disposeDrawingFont)
                                                {
                                                    drawingFont.Dispose();
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }

            Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "Kleinste angepasste Schriftgroesse: {0:0.00}px ({1})", smallestFontSize, smallestDescription));
            AssertTrue(smallestFontSize >= 5.0F, "Die angepasste Wertschrift darf nicht unter 5px schrumpfen.");
        }

        // ---------------------------------------------------------------------
        // B. Deckkraft ohne feste Obergrenze
        // ---------------------------------------------------------------------
        private static void TestBackgroundOpacityRangeWithoutCap()
        {
            Console.WriteLine();
            Console.WriteLine("== Deckkraft / Transparenzregler ==");
            int[] expected = new int[] { 255, 191, 128, 64, 0 };
            Color[] themes = new Color[] { Color.FromArgb(243, 243, 243), Color.FromArgb(32, 32, 32) };

            for (int themeIndex = 0; themeIndex < themes.Length; themeIndex++)
            {
                for (int i = 0; i < Transparencies.Length; i++)
                {
                    int transparency = Transparencies[i];
                    int expectedAlpha = expected[i];
                    using (TrafficPopupForm taskbarForm = CreateForm(PopupDisplayMode.MiniGraph, transparency, true, themes[themeIndex], 100, 96))
                    using (TrafficPopupForm desktopForm = CreateForm(PopupDisplayMode.MiniGraph, transparency, false, Color.Empty, 100, 96))
                    {
                        byte taskbarAlpha = (byte)InvokeInstance(taskbarForm, "GetStaticPanelBackgroundAlpha");
                        byte desktopAlpha = (byte)InvokeInstance(desktopForm, "GetStaticPanelBackgroundAlpha");
                        AssertEqual(expectedAlpha, (int)taskbarAlpha, string.Format("Taskleisten-Hintergrundalpha bei {0}% Transparenz ({1}).", transparency, themeIndex == 0 ? "hell" : "dunkel"));
                        AssertEqual((int)MonitorSettings.ToOpacityByte(transparency), (int)desktopAlpha, string.Format("Desktop-Hintergrundalpha bei {0}% Transparenz.", transparency));
                        AssertEqual(transparency < 100, (bool)InvokeInstance(taskbarForm, "ShouldDrawStaticBackgroundLayer"), string.Format("Statische Hintergrundebene bei {0}% Transparenz.", transparency));
                    }
                }
            }

            // Konstante darf nicht mehr als Deckkraftdeckel im Code stehen.
            string appearancePath = System.IO.Path.Combine(FindRepoRoot(), "src", "TrafficPopupForm.Appearance.cs");
            string appearanceSource = System.IO.File.ReadAllText(appearancePath);
            AssertTrue(appearanceSource.IndexOf("TaskbarIntegratedPanelMaxBackgroundAlpha", StringComparison.Ordinal) < 0, "Keine feste Taskleisten-Deckkraftgrenze mehr in Appearance.cs.");
        }

        // ---------------------------------------------------------------------
        // C. Gerenderte Deckkraft, weiche Kanten und Kreis bleiben erhalten
        // ---------------------------------------------------------------------
        private static void TestRenderedBackgroundOpacityAndPreservedDesignTransparency()
        {
            Console.WriteLine();
            Console.WriteLine("== Gerenderte Hintergrundalpha / Kreisanzeige ==");
            Color[] themes = new Color[] { Color.FromArgb(243, 243, 243), Color.FromArgb(32, 32, 32) };
            int[] expectedApprox = new int[] { 255, 191, 128, 64, 0 };

            for (int themeIndex = 0; themeIndex < themes.Length; themeIndex++)
            {
                int previousBackgroundAlpha = 256;
                for (int i = 0; i < Transparencies.Length; i++)
                {
                    int transparency = Transparencies[i];
                    using (TrafficPopupForm form = CreateForm(PopupDisplayMode.MiniGraph, transparency, true, themes[themeIndex], 100, 96))
                    using (Bitmap raw = RenderPopup(form))
                    {
                        string themeName = themeIndex == 0 ? "hell" : "dunkel";
                        AssertEqual(0, (int)raw.GetPixel(0, 0).A, string.Format("Abgerundete Ecke muss transparent bleiben ({0}, {1}%).", themeName, transparency));

                        // Rechts neben dem Kreis liegt die einstellbare Hintergrundebene:
                        // dort muss die Deckkraft dem Regler folgen. Die dunkle Textplatte
                        // links daneben ist eine separate Lesbarkeitsflaeche (siehe Test D).
                        int backgroundAlpha = raw.GetPixel(104, 10).A;
                        int expected = expectedApprox[i];
                        AssertTrue(
                            Math.Abs(backgroundAlpha - expected) <= 3,
                            string.Format("Hintergrunddeckkraft bei {0}% ({1}): erwartet ~{2}, tatsaechlich {3}.", transparency, themeName, expected, backgroundAlpha));
                        AssertTrue(
                            backgroundAlpha < previousBackgroundAlpha,
                            string.Format("Hintergrunddeckkraft muss mit steigender Transparenz sinken ({0}, {1}%): vorher {2}, jetzt {3}.", themeName, transparency, previousBackgroundAlpha, backgroundAlpha));
                        previousBackgroundAlpha = backgroundAlpha;

                        if (transparency < 100)
                        {
                            int ringCenterAlpha = raw.GetPixel(80, 29).A;
                            AssertTrue(ringCenterAlpha >= 250, string.Format("Kreis/Mitte muessen bei {0}% Hintergrundtransparenz deckend bleiben ({1}): Alpha {2}.", transparency, themeName, ringCenterAlpha));
                        }
                        else
                        {
                            AssertEqual(0, backgroundAlpha, string.Format("Bei 100% darf kein statischer Hintergrund gezeichnet werden ({0}).", themeName));
                            AssertEqual(0, (int)raw.GetPixel(4, 29).A, string.Format("Bei 100% bleibt der Textbereich ohne Hintergrund ({0}).", themeName));
                        }
                    }
                }
            }

            // Weiche, bewusst teildurchsichtige Kanten: Ecke/Radius muessen teildurchsichtige
            // Uebergaenge besitzen; Innenflaeche bei 0% deckend, bei 50% halb durchsichtig.
            using (TrafficPopupForm form = CreateForm(PopupDisplayMode.Standard, 0, true, Color.FromArgb(32, 32, 32), 100, 96))
            using (Bitmap raw = RenderPopup(form))
            {
                bool hasSoftCornerPixel = false;
                for (int y = 0; y < 8 && !hasSoftCornerPixel; y++)
                {
                    for (int x = 0; x < 8; x++)
                    {
                        int alpha = raw.GetPixel(x, y).A;
                        if (alpha > 0 && alpha < 255)
                        {
                            hasSoftCornerPixel = true;
                            break;
                        }
                    }
                }

                AssertTrue(hasSoftCornerPixel, "Der weiche Uebergang der abgerundeten Panelkante muss erhalten bleiben.");
            }

            // Simple-/SimpleBlue-Assets besitzen eigene Alpha-Kanten; bei 0% werden sie
            // unveraendert gezeichnet, bei 50% nur als Ganzes abgeschwaecht.
            foreach (PopupDisplayMode mode in new PopupDisplayMode[] { PopupDisplayMode.Simple, PopupDisplayMode.SimpleBlue })
            {
                using (TrafficPopupForm form0 = CreateForm(mode, 0, true, Color.FromArgb(243, 243, 243), 100, 96))
                using (Bitmap raw0 = RenderPopup(form0))
                using (TrafficPopupForm form50 = CreateForm(mode, 50, true, Color.FromArgb(243, 243, 243), 100, 96))
                using (Bitmap raw50 = RenderPopup(form50))
                {
                    AssertEqual(0, (int)raw0.GetPixel(0, 0).A, string.Format("{0}: Ecke bei 0% bleibt transparent.", mode));
                    int interiorPossible = 0;
                    int interiorAt50 = 0;
                    for (int y = 4; y < raw0.Height - 4; y++)
                    {
                        for (int x = 4; x < raw0.Width - 4; x++)
                        {
                            if (raw0.GetPixel(x, y).A == 255 && raw50.GetPixel(x, y).A < 200)
                            {
                                interiorPossible = raw0.GetPixel(x, y).A;
                                interiorAt50 = raw50.GetPixel(x, y).A;
                                break;
                            }
                        }

                        if (interiorPossible == 255)
                        {
                            break;
                        }
                    }

                    AssertEqual(255, interiorPossible, string.Format("{0}: Deckende Innenflaeche bei 0% erhalten.", mode));
                    AssertTrue(interiorAt50 > 0 && interiorAt50 <= 160, string.Format("{0}: Innenflaeche bei 50% etwa halbtransparent (Alpha {1}).", mode, interiorAt50));
                }
            }
        }

        // ---------------------------------------------------------------------
        // D. Lesbarkeit ueber urspruengliche Signalfarben + dunkle Textplatte
        // ---------------------------------------------------------------------
        private static void TestTaskbarSignalColorsAndTextPlate()
        {
            Console.WriteLine();
            Console.WriteLine("== Urspruengliche Signalfarben / Textplatte Taskleiste ==");
            Color warmLightTaskbar = Color.FromArgb(245, 232, 210);
            Color darkTaskbar = Color.FromArgb(32, 32, 32);

            using (TrafficPopupForm lightForm = CreateForm(PopupDisplayMode.MiniGraph, 0, true, warmLightTaskbar, 100, 96))
            using (TrafficPopupForm darkForm = CreateForm(PopupDisplayMode.MiniGraph, 0, true, darkTaskbar, 100, 96))
            {
                AssertTrue((bool)InvokeInstance(lightForm, "IsLightTaskbarSurface"), "Helle Taskleiste muss als hell erkannt werden.");
                AssertTrue(!(bool)InvokeInstance(darkForm, "IsLightTaskbarSurface"), "Dunkle Taskleiste darf nicht als hell gelten.");

                // Urspruengliche, leuchtende Taskleisten-Farben von 1.4.61: Hauptwerte werden
                // bei taskbar-integriertem Betrieb Richtung Weiss aufgehellt, Beschriftungen
                // behalten ihre Basisfarben. Keine Abdunklung.
                Color crispDownload = (Color)typeof(TrafficPopupForm)
                    .GetMethod("GetCrispTaskbarIntegratedValueColor", StaticFlags)
                    .Invoke(null, new object[] { Color.FromArgb(255, 182, 28) });
                Color crispUpload = (Color)typeof(TrafficPopupForm)
                    .GetMethod("GetCrispTaskbarIntegratedValueColor", StaticFlags)
                    .Invoke(null, new object[] { Color.FromArgb(72, 255, 96) });
                AssertEqual(255, crispDownload.R, "Download-Hauptwert R unveraendert hell.");
                AssertEqual(214, crispDownload.G, "Download-Hauptwert G unveraendert hell.");
                AssertEqual(128, crispDownload.B, "Download-Hauptwert B unveraendert hell.");
                AssertEqual(123, crispUpload.R, "Upload-Hauptwert R unveraendert hell.");
                AssertEqual(255, crispUpload.G, "Upload-Hauptwert G unveraendert hell.");
                AssertEqual(141, crispUpload.B, "Upload-Hauptwert B unveraendert hell.");

                foreach (TrafficPopupForm form in new TrafficPopupForm[] { lightForm, darkForm })
                {
                    GetLabel(form, "downloadValueLabel").Text = "999 KB/s";
                    GetLabel(form, "uploadValueLabel").Text = "64,3 KB/s";
                }

                using (Bitmap lightRaw = RenderPopup(lightForm))
                using (Bitmap darkRaw = RenderPopup(darkForm))
                {
                    // 1. Die gerenderten Textpixel muessen auf heller wie dunkler Taskleiste
                    //    die leuchtenden Originalfarben enthalten (kein dunkles Brauergruen).
                    int lightWarm;
                    int lightGreen;
                    int darkWarm;
                    int darkGreen;
                    CountBrightSignalPixels(lightRaw, out lightWarm, out lightGreen);
                    CountBrightSignalPixels(darkRaw, out darkWarm, out darkGreen);
                    AssertTrue(lightWarm >= 20, string.Format("Helle Taskleiste: leuchtende Download-Farbe fehlt ({0} helle Warmpixel).", lightWarm));
                    AssertTrue(lightGreen >= 20, string.Format("Helle Taskleiste: leuchtende Upload-Farbe fehlt ({0} helle Gruenpixel).", lightGreen));
                    AssertTrue(darkWarm >= 20, string.Format("Dunkle Taskleiste: leuchtende Download-Farbe fehlt ({0} helle Warmpixel).", darkWarm));
                    AssertTrue(darkGreen >= 20, string.Format("Dunkle Taskleiste: leuchtende Upload-Farbe fehlt ({0} helle Gruenpixel).", darkGreen));

                    // 2. Passende Hintergrundgestaltung im Textbereich der hellen Taskleiste:
                    //    dunkle, kuehle Glasplatte unter beiden Wertezeilen bis an den Kreis.
                    Color plateMiddle = lightRaw.GetPixel(30, 24);
                    Color plateRight = lightRaw.GetPixel(50, 24);
                    Color plateBottom = lightRaw.GetPixel(30, 40);
                    AssertTrue(RelativeLuminance(plateMiddle) <= 0.08D, string.Format("Textplatte Mitte muss dunkel sein: RGB({0},{1},{2}).", plateMiddle.R, plateMiddle.G, plateMiddle.B));
                    AssertTrue(RelativeLuminance(plateRight) <= 0.10D, string.Format("Textplatte muss bis unter die Einheit reichen: RGB({0},{1},{2}).", plateRight.R, plateRight.G, plateRight.B));
                    AssertTrue(RelativeLuminance(plateBottom) <= 0.08D, string.Format("Textplatte unten muss dunkel sein: RGB({0},{1},{2}).", plateBottom.R, plateBottom.G, plateBottom.B));

                    // 3. Der Rest des Panels behaelt die helle, warme Taskleisten-Anpassung;
                    //    nicht das ganze Panel wird dunkel oder opaque umgestaltet.
                    Color panelOutsidePlate = lightRaw.GetPixel(104, 10);
                    AssertTrue(panelOutsidePlate.A == 255 && panelOutsidePlate.R > 180 && panelOutsidePlate.G > 170,
                        string.Format("Panel ausserhalb der Textplatte muss hell bleiben (0% Deckkraft): RGBA({0},{1},{2},{3}).", panelOutsidePlate.R, panelOutsidePlate.G, panelOutsidePlate.B, panelOutsidePlate.A));

                    // 3b. Verlaufslinien und ihr weicher Rand liegen vollstaendig auf der
                    //     dunklen Anzeigeflaeche (kein Abschneiden am unteren Fensterrand).
                    int[] bottomSampleXs = new int[] { 15, 30, 45 };
                    for (int i = 0; i < bottomSampleXs.Length; i++)
                    {
                        Color bottomPixel = lightRaw.GetPixel(bottomSampleXs[i], 48);
                        AssertEqual(255, (int)bottomPixel.A, string.Format("Verlaufsbereich unten (x={0}, y=48) muss auf der deckenden Anzeigeflaeche liegen.", bottomSampleXs[i]));
                        AssertTrue(bottomPixel.B <= 160, string.Format("Verlaufsbereich unten (x={0}, y=48) darf nicht auf hellem Taskleistenbereich liegen: RGB({1},{2},{3}).", bottomSampleXs[i], bottomPixel.R, bottomPixel.G, bottomPixel.B));
                    }

                    // 3c. Die dunkle Anzeigeflaeche ist exakt so hoch wie der sichtbare Kreis
                    //     (MiniGraph-Taskleiste: sichtbarer Ring 42 px, Meter-Rechteck 48 px)
                    //     und auf derselben Hoehe; sie ist nicht hoeher als der Kreisdurchmesser.
                    Rectangle lightMeterBounds = (Rectangle)typeof(TrafficPopupForm).GetMethod("GetDownloadMeterBounds", Inst).Invoke(lightForm, null);
                    Rectangle visibleRingBounds = (Rectangle)InvokeInstance(lightForm, "GetVisibleTaskbarRingBounds", lightMeterBounds);
                    AssertTrue(visibleRingBounds.Height > 0 && visibleRingBounds.Height < lightMeterBounds.Height,
                        string.Format("Sichtbarer MiniGraph-Ring muss kleiner als das Meter-Rechteck sein ({0} < {1}).", visibleRingBounds.Height, lightMeterBounds.Height));
                    Color plateTopInside = lightRaw.GetPixel(30, visibleRingBounds.Top);
                    Color plateBottomInside = lightRaw.GetPixel(30, visibleRingBounds.Bottom - 1);
                    Color abovePlate = lightRaw.GetPixel(30, visibleRingBounds.Top - 1);
                    Color belowPlate = lightRaw.GetPixel(30, visibleRingBounds.Bottom);
                    AssertTrue(plateTopInside.A == 255 && plateTopInside.R < 160 && plateTopInside.B < 180,
                        string.Format("Textplatte muss oben mit dem sichtbaren Kreis beginnen (y={0}): RGB({1},{2},{3}).", visibleRingBounds.Top, plateTopInside.R, plateTopInside.G, plateTopInside.B));
                    AssertTrue(plateBottomInside.A == 255 && plateBottomInside.B <= 160,
                        string.Format("Textplatte muss unten mit dem sichtbaren Kreis enden (y={0}): RGB({1},{2},{3}).", visibleRingBounds.Bottom - 1, plateBottomInside.R, plateBottomInside.G, plateBottomInside.B));
                    AssertTrue(abovePlate.R > 180 && abovePlate.G > 170 && belowPlate.R > 180 && belowPlate.G > 170,
                        string.Format("Textplatte darf nicht ueber den sichtbaren Kreisdurchmesser hinausragen: oben RGB({0},{1},{2}), unten RGB({3},{4},{5}).", abovePlate.R, abovePlate.G, abovePlate.B, belowPlate.R, belowPlate.G, belowPlate.B));

                    // 4. Kontrast der leuchtenden Originalfarben gegen die dunkle Platte.
                    Color[] signalColors = new Color[]
                    {
                        crispDownload,
                        crispUpload,
                        Color.FromArgb(255, 220, 118),
                        Color.FromArgb(170, 255, 164)
                    };
                    string[] signalNames = new string[] { "Download-Wert", "Upload-Wert", "Download-Beschriftung", "Upload-Beschriftung" };
                    for (int i = 0; i < signalColors.Length; i++)
                    {
                        double contrast = GetContrastRatio(signalColors[i], plateMiddle);
                        Console.WriteLine(string.Format(
                            CultureInfo.InvariantCulture,
                            "{0,-22} RGB({1},{2},{3}) auf Textplatte RGB({4},{5},{6}): Kontrast {7:0.00}:1",
                            signalNames[i], signalColors[i].R, signalColors[i].G, signalColors[i].B, plateMiddle.R, plateMiddle.G, plateMiddle.B, contrast));
                        AssertTrue(contrast >= 4.5D, string.Format("{0} muss auf der dunklen Textplatte mindestens 4,5:1 erreichen ({1:0.00}).", signalNames[i], contrast));
                    }

                    // 5. Dunkle Taskleiste bleibt unveraendert dunkel hinter dem Text.
                    Color darkPlate = darkRaw.GetPixel(30, 24);
                    AssertTrue(RelativeLuminance(darkPlate) <= 0.08D, string.Format("Dunkle Taskleiste: Textplatte bleibt dunkel RGB({0},{1},{2}).", darkPlate.R, darkPlate.G, darkPlate.B));
                }

                // 6. Die linke Anzeigeflaeche darf bei 25/50/75 % nicht auswaschen
                //    ("weisser Schleier"): sie bleibt deckend und farblich identisch zum
                //    klaren Zustand bei 0 %. Nur der Bereich rechts/um den Kreis folgt dem Regler.
                int[] intermediateTransparencies = new int[] { 25, 50, 75 };
                int[] expectedOutsideAlpha = new int[] { 191, 128, 64 };
                Color referencePlate = Color.Empty;
                using (TrafficPopupForm zeroForm = CreateForm(PopupDisplayMode.MiniGraph, 0, true, warmLightTaskbar, 100, 96))
                using (Bitmap zeroRaw = RenderPopup(zeroForm))
                {
                    referencePlate = zeroRaw.GetPixel(30, 24);
                }

                for (int i = 0; i < intermediateTransparencies.Length; i++)
                {
                    int transparency = intermediateTransparencies[i];
                    using (TrafficPopupForm form = CreateForm(PopupDisplayMode.MiniGraph, transparency, true, warmLightTaskbar, 100, 96))
                    using (Bitmap raw = RenderPopup(form))
                    {
                        Color plate = raw.GetPixel(30, 24);
                        Color bottom = raw.GetPixel(30, 48);
                        Color outside = raw.GetPixel(104, 10);
                        AssertEqual(255, (int)plate.A, string.Format("Linke Anzeigeflaeche muss bei {0}% deckend bleiben.", transparency));
                        AssertEqual((int)referencePlate.R, (int)plate.R, string.Format("Linke Anzeigeflaeche R bei {0}% ohne Schleier identisch zu 0%.", transparency));
                        AssertEqual((int)referencePlate.G, (int)plate.G, string.Format("Linke Anzeigeflaeche G bei {0}% ohne Schleier identisch zu 0%.", transparency));
                        AssertEqual((int)referencePlate.B, (int)plate.B, string.Format("Linke Anzeigeflaeche B bei {0}% ohne Schleier identisch zu 0%.", transparency));
                        AssertEqual(255, (int)bottom.A, string.Format("Verlaufslinien unten bleiben bei {0}% auf der deckenden Anzeigeflaeche.", transparency));
                        AssertTrue(RelativeLuminance(plate) <= 0.08D, string.Format("Linke Anzeigeflaeche bei {0}% muss dunkel/klar sein: RGB({1},{2},{3}).", transparency, plate.R, plate.G, plate.B));
                        AssertTrue(
                            Math.Abs((int)outside.A - expectedOutsideAlpha[i]) <= 3,
                            string.Format("Bereich rechts des Kreises muss bei {0}% dem Regler folgen: erwartet ~{1}, tatsaechlich {2}.", transparency, expectedOutsideAlpha[i], outside.A));
                    }
                }
            }
        }

        // ---------------------------------------------------------------------
        // D2. Taskleisten-Thema: Cache-Invalidierung und stabiler Fallback
        // ---------------------------------------------------------------------
        private static void TestTaskbarThemeRefreshAndSamplingFallback()
        {
            Console.WriteLine();
            Console.WriteLine("== Taskleisten-Thema / Cache ==");
            MethodInfo themeChangedMethod = typeof(TrafficPopupForm).GetMethod("HasTaskbarVisualThemeChanged", StaticFlags);
            MethodInfo createThemeMethod = typeof(TrafficPopupForm).GetMethod("CreateTaskbarVisualThemeFromColor", StaticFlags);
            TaskbarVisualTheme lightTheme = (TaskbarVisualTheme)createThemeMethod.Invoke(null, new object[] { Color.FromArgb(245, 232, 210), (byte)34 });
            TaskbarVisualTheme darkTheme = (TaskbarVisualTheme)createThemeMethod.Invoke(null, new object[] { Color.FromArgb(32, 32, 32), (byte)34 });
            TaskbarVisualTheme stepOneTheme = (TaskbarVisualTheme)createThemeMethod.Invoke(null, new object[] { Color.FromArgb(249, 234, 214), (byte)34 });
            TaskbarVisualTheme stepTwoTheme = (TaskbarVisualTheme)createThemeMethod.Invoke(null, new object[] { Color.FromArgb(253, 236, 218), (byte)34 });
            TaskbarVisualTheme darkEdgeTheme = (TaskbarVisualTheme)createThemeMethod.Invoke(null, new object[] { Color.FromArgb(138, 138, 138), (byte)34 });
            TaskbarVisualTheme lightEdgeTheme = (TaskbarVisualTheme)createThemeMethod.Invoke(null, new object[] { Color.FromArgb(142, 142, 142), (byte)34 });

            AssertTrue(!TrafficPopupForm.IsLightTaskbarColor(Color.FromArgb(138, 138, 138)), "RGB(138,138,138) liegt unter der Helligkeitsgrenze (dunkel).");
            AssertTrue(TrafficPopupForm.IsLightTaskbarColor(Color.FromArgb(142, 142, 142)), "RGB(142,142,142) liegt ueber der Helligkeitsgrenze (hell).");
            AssertTrue((bool)themeChangedMethod.Invoke(null, new object[] { darkEdgeTheme, lightEdgeTheme }),
                "Wechsel der Hell-/Dunkel-Klassifizierung muss trotz Kanalabweichung 4 < Toleranz 8 invalidieren.");
            AssertTrue((bool)themeChangedMethod.Invoke(null, new object[] { lightEdgeTheme, darkEdgeTheme }),
                "Wechsel hell -> dunkel an der Helligkeitsgrenze muss invalidieren.");

            AssertTrue(!(bool)themeChangedMethod.Invoke(null, new object[] { lightTheme, lightTheme }), "Gleiches Taskleisten-Thema darf keinen Neuaufbau ausloesen.");
            AssertTrue(!(bool)themeChangedMethod.Invoke(null, new object[] { lightTheme, stepOneTheme }), "Kleine Abtastschwankung (<=4 Kanaele) darf keinen Neuaufbau ausloesen.");
            AssertTrue(!(bool)themeChangedMethod.Invoke(null, new object[] { stepOneTheme, stepTwoTheme }), "Zwei aufeinanderfolgende kleine Schritte liegen einzeln unter der Toleranz.");
            AssertTrue((bool)themeChangedMethod.Invoke(null, new object[] { lightTheme, stepTwoTheme }), "Kumulierte Abweichung zur gerenderten Flaeche (>=8 Kanaele) muss erkannt werden.");
            AssertTrue((bool)themeChangedMethod.Invoke(null, new object[] { lightTheme, darkTheme }), "Themenwechsel hell -> dunkel muss Neuaufbau ausloesen.");

            using (TrafficPopupForm form = CreateForm(PopupDisplayMode.MiniGraph, 50, true, Color.FromArgb(245, 232, 210), 100, 96))
            {
                // Tatsaechlichen gerenderten Hintergrundzustand als Vergleichsbasis setzen.
                using (Bitmap initial = RenderPopup(form)) { }
                SetField(form, "staticSurfaceDirty", false);
                AssertTrue((bool)GetField(form, "hasRenderedTaskbarTheme"), "Nach dem ersten Rendern muss der gerenderte Taskleisten-Zustand bekannt sein.");

                TaskbarIntegrationSnapshot sameLight = CreateSnapshot(Color.FromArgb(245, 232, 210), lightTheme);
                InvokeInstance(form, "AttachTaskbarSnapshot", sameLight);
                AssertTrue(!(bool)GetField(form, "staticSurfaceDirty"), "Unveraendertes Taskleisten-Thema darf die statische Ebene nicht unnoetig neu aufbauen.");

                // Schritt 1: +4 Kanaele gegenueber dem gerenderten Stand -> noch toleriert.
                TaskbarIntegrationSnapshot firstStep = CreateSnapshot(Color.FromArgb(249, 234, 214), stepOneTheme);
                InvokeInstance(form, "AttachTaskbarSnapshot", firstStep);
                AssertTrue(!(bool)GetField(form, "staticSurfaceDirty"), "Erster kleiner Schritt (+4) darf den Cache noch nicht verwerfen.");
                AssertEqual((int)lightTheme.TaskbarColor.R, (int)((TaskbarVisualTheme)GetField(form, "renderedTaskbarTheme")).TaskbarColor.R, "Vergleichsbasis bleibt der gerenderte Stand, nicht der letzte Messwert.");

                // Schritt 2: erneut +4 gegenueber Schritt 1, aber +8 gegenueber dem gerenderten Stand.
                // Die alte Logik verglich Schritt 2 mit Schritt 1 und verpasste den kumulierten Fehler.
                TaskbarIntegrationSnapshot secondStep = CreateSnapshot(Color.FromArgb(253, 236, 218), stepTwoTheme);
                InvokeInstance(form, "AttachTaskbarSnapshot", secondStep);
                AssertTrue((bool)GetField(form, "staticSurfaceDirty"), "Kumulierte kleine Farbaenderung (+8 gegenueber gerendertem Stand) muss Cache invalidieren.");

                // Neuaufbau mit dem aktuellen Zustand aktualisiert die Vergleichsbasis.
                using (Bitmap rebuilt = RenderPopup(form)) { }
                SetField(form, "staticSurfaceDirty", false);
                TaskbarVisualTheme renderedAfterRebuild = (TaskbarVisualTheme)GetField(form, "renderedTaskbarTheme");
                AssertEqual(253, (int)renderedAfterRebuild.TaskbarColor.R, "Nach Neuaufbau ist der neue Zustand die gerenderte Vergleichsbasis.");

                // Mehrfach fehlgeschlagener Farbabgriff (leere/ungueltige Flaeche) muss das
                // zuletzt gueltige Thema behalten und darf nicht dunkel zurueckfallen.
                MethodInfo createTaskbarTheme = typeof(TrafficPopupForm).GetMethod("CreateTaskbarVisualTheme", Inst);
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    TaskbarVisualTheme retainedTheme = (TaskbarVisualTheme)createTaskbarTheme.Invoke(
                        form,
                        new object[] { Rectangle.Empty, new Rectangle[0] });
                    AssertEqual((int)stepTwoTheme.TaskbarColor.R, (int)retainedTheme.TaskbarColor.R, "Fehlgeschlagener Abgriff " + (attempt + 1) + ": zuletzt gueltiges Thema R bleibt erhalten.");
                    AssertEqual((int)stepTwoTheme.TaskbarColor.G, (int)retainedTheme.TaskbarColor.G, "Fehlgeschlagener Abgriff " + (attempt + 1) + ": zuletzt gueltiges Thema G bleibt erhalten.");
                    AssertEqual((int)stepTwoTheme.TaskbarColor.B, (int)retainedTheme.TaskbarColor.B, "Fehlgeschlagener Abgriff " + (attempt + 1) + ": zuletzt gueltiges Thema B bleibt erhalten.");
                }

                // Wiederherstellung nach Fehlern: naechster gueltiger dunkler Messwert wird
                // gegen die gerenderte helle Flaeche verglichen und loest Neuaufbau aus.
                TaskbarIntegrationSnapshot changedDark = CreateSnapshot(Color.FromArgb(32, 32, 32), darkTheme);
                InvokeInstance(form, "AttachTaskbarSnapshot", changedDark);
                AssertTrue((bool)GetField(form, "staticSurfaceDirty"), "Wiederhergestellter dunkler Messwert muss gegenueber gerenderter heller Flaeche invalidieren.");
            }

            // Praxisnaher Ebenenabgleich an der Helligkeitsgrenze: statisch gerendert wurde
            // dunkel (138), dynamische Ebene wuerde nach neuem Snapshot hell (142) liefern.
            using (TrafficPopupForm edgeForm = CreateForm(PopupDisplayMode.MiniGraph, 50, true, Color.FromArgb(138, 138, 138), 100, 96))
            {
                using (Bitmap baseline = RenderPopup(edgeForm)) { }
                SetField(edgeForm, "staticSurfaceDirty", false);
                AssertTrue(!(bool)InvokeInstance(edgeForm, "IsLightTaskbarSurface"), "Gerenderter Ausgangszustand an der Grenze ist dunkel.");
                TaskbarIntegrationSnapshot crossing = CreateSnapshot(Color.FromArgb(142, 142, 142), lightEdgeTheme);
                InvokeInstance(edgeForm, "AttachTaskbarSnapshot", crossing);
                AssertTrue((bool)InvokeInstance(edgeForm, "IsLightTaskbarSurface"), "Neuer Zustand an der Grenze ist hell.");
                AssertTrue((bool)GetField(edgeForm, "staticSurfaceDirty"), "Statische und dynamische Ebene duerfen nach Grenzueberschreitung nicht auseinanderlaufen.");
            }
        }

        // ---------------------------------------------------------------------
        // D3. Kontextmenue: Schliessregel und Anker am Tray-Symbol
        // ---------------------------------------------------------------------
        private static void TestSharedMenuDismissAndPlacementPolicy()
        {
            Console.WriteLine();
            Console.WriteLine("== Kontextmenue: Schliessen / Anker ==");
            AssertTrue(TrafficViewContext.ShouldDismissSharedMenu(false, true, true, false), "Aussenklick nach Armierung muss das Menue schliessen.");
            AssertTrue(!TrafficViewContext.ShouldDismissSharedMenu(false, true, true, true), "Klick innerhalb des Menues darf es nicht schliessen.");
            AssertTrue(!TrafficViewContext.ShouldDismissSharedMenu(false, true, false, false), "Noch gehaltene Oeffnungs-Taste darf nicht sofort schliessen.");
            AssertTrue(!TrafficViewContext.ShouldDismissSharedMenu(false, false, true, false), "Ohne gedrueckte Maustaste bleibt das Menue offen.");
            AssertTrue(TrafficViewContext.ShouldDismissSharedMenu(true, false, false, true), "Escape muss das Menue schliessen.");
            AssertTrue(TrafficViewContext.ShouldSuppressSharedMenuEscape(true), "Escape darf geschluckt werden, wenn das TrafficView-Menue den Eingabekontext besitzt.");
            AssertTrue(!TrafficViewContext.ShouldSuppressSharedMenuEscape(false), "Escape einer fremden aktiven Anwendung darf nicht geschluckt werden.");

            Rectangle iconRect = new Rectangle(1840, 1340, 32, 32);
            Point anchored = TrafficViewContext.ResolveTrayContextMenuAnchorPoint(true, iconRect, new Point(10, 10));
            AssertEqual(1840, anchored.X, "Tray-Menue wird am Symbol verankert (X).");
            AssertEqual(1340, anchored.Y, "Tray-Menue wird am Symbol verankert (Y).");
            Point fallback = TrafficViewContext.ResolveTrayContextMenuAnchorPoint(false, Rectangle.Empty, new Point(10, 20));
            AssertEqual(10, fallback.X, "Ohne Symbolrechteck dient die Klickposition als Fallback (X).");
            AssertEqual(20, fallback.Y, "Ohne Symbolrechteck dient die Klickposition als Fallback (Y).");
        }

        private static TaskbarIntegrationSnapshot CreateSnapshot(Color taskbarColor, TaskbarVisualTheme theme)
        {
            TaskbarIntegrationSnapshot snapshot = new TaskbarIntegrationSnapshot();
            snapshot.Edge = AppBarEdge.Bottom;
            snapshot.Bounds = new Rectangle(0, 900, 1800, 62);
            snapshot.ScreenBounds = new Rectangle(0, 0, 1800, 962);
            snapshot.OccupiedBounds = new Rectangle[0];
            snapshot.Theme = theme;
            return snapshot;
        }

        private static void CountBrightSignalPixels(Bitmap raw, out int warmCount, out int greenCount)
        {
            warmCount = 0;
            greenCount = 0;
            int maxX = Math.Min(raw.Width, 58);
            int maxY = Math.Min(raw.Height, 46);
            for (int y = 0; y < maxY; y++)
            {
                for (int x = 0; x < maxX; x++)
                {
                    Color pixel = raw.GetPixel(x, y);
                    if (pixel.A < 180)
                    {
                        continue;
                    }

                    if (pixel.R >= 225 && pixel.G >= 165 && pixel.B <= 165 && pixel.R - pixel.B >= 70)
                    {
                        warmCount++;
                    }

                    if (pixel.G >= 220 && pixel.R <= 185 && pixel.B >= 70 && pixel.G - pixel.R >= 55)
                    {
                        greenCount++;
                    }
                }
            }
        }

        // ---------------------------------------------------------------------
        // E. Alle fuenf Anzeigemodi rendern
        // ---------------------------------------------------------------------
        private static void TestAllDisplayModesRender()
        {
            Console.WriteLine();
            Console.WriteLine("== Anzeigemodi ==");
            int[] desktopTransparencies = new int[] { 0, 50, 100 };
            int[] taskbarTransparencies = new int[] { 0, 50, 100 };

            foreach (PopupDisplayMode mode in AllModes)
            {
                foreach (int transparency in desktopTransparencies)
                {
                    using (TrafficPopupForm form = CreateForm(mode, transparency, false, Color.Empty, 100, 96))
                    using (Bitmap raw = RenderPopup(form))
                    {
                        VerifyRenderedPopup(raw, mode, transparency, false);
                    }
                }

                foreach (int transparency in taskbarTransparencies)
                {
                    using (TrafficPopupForm form = CreateForm(mode, transparency, true, Color.FromArgb(243, 243, 243), 100, 96))
                    using (Bitmap raw = RenderPopup(form))
                    {
                        VerifyRenderedPopup(raw, mode, transparency, true);
                    }
                }
            }
        }

        private static void VerifyRenderedPopup(Bitmap raw, PopupDisplayMode mode, int transparency, bool taskbar)
        {
            checks++;
            bool hasVisiblePixels = false;
            bool hasColorAccent = false;
            for (int y = 0; y < raw.Height && !(hasVisiblePixels && hasColorAccent); y++)
            {
                for (int x = 0; x < raw.Width; x++)
                {
                    Color pixel = raw.GetPixel(x, y);
                    if (pixel.A > 200)
                    {
                        hasVisiblePixels = true;
                    }

                    if (pixel.A > 200 && ((pixel.R > 180 && pixel.G > 80 && pixel.B < 110) || (pixel.R < 150 && pixel.G > 180 && pixel.B < 170)))
                    {
                        hasColorAccent = true;
                        break;
                    }
                }
            }

            if (!hasVisiblePixels || !hasColorAccent || raw.GetPixel(0, 0).A != 0)
            {
                failures++;
                Console.WriteLine(string.Format(
                    "FAIL  Darstellung {0}, Taskbar={1}, {2}%: sichtbar={3}, Farbakzent={4}, EckeAlpha={5}.",
                    mode, taskbar, transparency, hasVisiblePixels, hasColorAccent, raw.GetPixel(0, 0).A));
            }
        }

        // ---------------------------------------------------------------------
        // Hilfsfunktionen
        // ---------------------------------------------------------------------
        private static TrafficPopupForm CreateForm(PopupDisplayMode mode, int transparency, bool taskbar, Color taskbarColor, int scale, int dpi)
        {
            MonitorSettings settings = new MonitorSettings(
                MonitorSettings.AutomaticAdapterId,
                "Testadapter",
                10D * 1024D * 1024D,
                10D * 1024D * 1024D,
                2D * 1024D * 1024D,
                true,
                true,
                transparency,
                "de",
                false,
                0,
                0,
                scale,
                "08",
                mode,
                PopupSectionMode.Both,
                false,
                taskbar,
                false,
                PopupSectionMode.Both);
            TrafficPopupForm form = new TrafficPopupForm(settings);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-4000, -4000);
            SetField(form, "currentDpi", dpi);
            typeof(TrafficPopupForm)
                .GetMethod("ApplyDpiLayout", Inst, null, new Type[] { typeof(int), typeof(bool) }, null)
                .Invoke(form, new object[] { dpi, false });

            if (taskbar)
            {
                int thickness = (int)Math.Round(62D * dpi / 96D);
                MethodInfo themeMethod = typeof(TrafficPopupForm).GetMethod("CreateTaskbarVisualThemeFromColor", StaticFlags);
                TaskbarVisualTheme theme = (TaskbarVisualTheme)themeMethod.Invoke(null, new object[] { taskbarColor, (byte)34 });
                TaskbarIntegrationSnapshot snapshot = new TaskbarIntegrationSnapshot();
                snapshot.Edge = AppBarEdge.Bottom;
                snapshot.Bounds = new Rectangle(0, 900, 1800, thickness);
                snapshot.ScreenBounds = new Rectangle(0, 0, 1800, 900 + thickness);
                snapshot.OccupiedBounds = new Rectangle[0];
                snapshot.Theme = theme;
                InvokeInstance(form, "AttachTaskbarSnapshot", snapshot);
            }

            return form;
        }

        private static Bitmap RenderPopup(TrafficPopupForm form)
        {
            Bitmap raw = new Bitmap(form.ClientSize.Width, form.ClientSize.Height, PixelFormat.Format32bppArgb);
            using (Graphics graphics = Graphics.FromImage(raw))
            {
                graphics.Clear(Color.Transparent);
                typeof(TrafficPopupForm).GetMethod("RenderPopupSurface", Inst).Invoke(form, new object[] { graphics });
            }

            return raw;
        }

        private static Label GetLabel(TrafficPopupForm form, string fieldName)
        {
            return (Label)GetField(form, fieldName);
        }

        private static object GetField(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name, Inst);
            if (field == null)
            {
                throw new MissingFieldException(target.GetType().FullName, name);
            }

            return field.GetValue(target);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, Inst);
            if (field == null)
            {
                throw new MissingFieldException(target.GetType().FullName, name);
            }

            field.SetValue(target, value);
        }

        private static object InvokeInstance(object target, string name, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(name, Inst);
            if (method == null)
            {
                throw new MissingMethodException(target.GetType().FullName, name);
            }

            return method.Invoke(target, arguments);
        }

        private static double GetContrastRatio(Color foreground, Color background)
        {
            double first = RelativeLuminance(foreground);
            double second = RelativeLuminance(background);
            double lighter = Math.Max(first, second);
            double darker = Math.Min(first, second);
            return (lighter + 0.05D) / (darker + 0.05D);
        }

        private static double RelativeLuminance(Color color)
        {
            double red = LinearizeColorChannel(color.R);
            double green = LinearizeColorChannel(color.G);
            double blue = LinearizeColorChannel(color.B);
            return (0.2126D * red) + (0.7152D * green) + (0.0722D * blue);
        }

        private static double LinearizeColorChannel(int channel)
        {
            double value = channel / 255D;
            return value <= 0.03928D ? value / 12.92D : Math.Pow((value + 0.055D) / 1.055D, 2.4D);
        }

        private static string FindRepoRoot()
        {
            string directory = System.IO.Path.GetDirectoryName(typeof(PopupDisplayTests).Assembly.Location);
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(directory); i++)
            {
                if (System.IO.File.Exists(System.IO.Path.Combine(directory, "src", "TrafficPopupForm.Appearance.cs")))
                {
                    return directory;
                }

                directory = System.IO.Path.GetDirectoryName(directory);
            }

            throw new System.IO.DirectoryNotFoundException("Projektwurzel mit src\\TrafficPopupForm.Appearance.cs nicht gefunden.");
        }

        private static void AssertEqual(int expected, int actual, string message)
        {
            checks++;
            if (expected != actual)
            {
                failures++;
                Console.WriteLine("FAIL  " + message + " Erwartet=" + expected + " Tatsaechlich=" + actual);
            }
        }

        private static void AssertEqual(bool expected, bool actual, string message)
        {
            checks++;
            if (expected != actual)
            {
                failures++;
                Console.WriteLine("FAIL  " + message + " Erwartet=" + expected + " Tatsaechlich=" + actual);
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            checks++;
            if (!condition)
            {
                failures++;
                Console.WriteLine("FAIL  " + message);
            }
        }
    }
}
