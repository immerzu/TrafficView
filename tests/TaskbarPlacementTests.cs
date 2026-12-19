using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Regressionstests TV-TASKBAR-001/002: Taskleisten-Platzierung mit simulierten Taskleisten.
    /// - Popup-Skalierung 90..150 % (110/125/150 duerfen nicht an der Hoehe scheitern).
    /// - DPI 96/120/144/168/192 horizontal und vertikal mit demselben DPI-Randabstand
    ///   in Groessenberechnung und Platzierung (DPI 120: Inset 3, nutzbare Hoehe 95).
    /// - Tatsaechlich zu kleine freie Flaeche wird weiter abgelehnt.
    /// </summary>
    internal static class TaskbarPlacementTests
    {
        private const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
        private static int failures;
        private static int checks;

        [STAThread]
        private static int Main()
        {
            try
            {
                Application.EnableVisualStyles();
                TestProblemCaseDpi120();
                TestScaleAtDpi96();
                TestDpiMatrix();
                TestNarrowTaskbarStillRejected();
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
                failures == 0 ? "Taskbar placement tests passed." : "Taskbar placement tests FAILED."));
            return failures == 0 ? 0 : 1;
        }

        // Realer Problemfall vom 2026-12-19 (E:\Downloads\!rar\TrafficView.log, DPI 120, Taskbar 101 px).
        private static void TestProblemCaseDpi120()
        {
            Rectangle taskbar = new Rectangle(0, 1339, 2560, 101);
            Rectangle screen = new Rectangle(0, 0, 2560, 1440);
            Rectangle[] occupied = new Rectangle[]
            {
                new Rectangle(68, 1339, 50, 101), new Rectangle(0, 1339, 68, 101),
                new Rectangle(2281, 1339, 279, 101), new Rectangle(2551, 1339, 9, 101),
                new Rectangle(2521, 1339, 30, 101), new Rectangle(2431, 1339, 90, 101),
                new Rectangle(2281, 1339, 150, 101), new Rectangle(118, 1339, 55, 101),
                new Rectangle(172, 1339, 55, 101), new Rectangle(222, 1339, 39, 101),
                new Rectangle(273, 1339, 36, 101), new Rectangle(321, 1339, 40, 101),
                new Rectangle(521, 1339, 40, 101), new Rectangle(725, 1339, 32, 101),
                new Rectangle(923, 1339, 36, 101), new Rectangle(1123, 1339, 36, 101)
            };

            CheckCase("Problemfall DPI120 100%", 120, 100, AppBarEdge.Bottom, taskbar, screen, occupied, true, 99, 95, 3);
        }

        // Hauptrechner: DPI 96, Taskbar 62 px, Skalierung 90/100/110/125/150 %.
        private static void TestScaleAtDpi96()
        {
            Rectangle taskbar = new Rectangle(0, 761, 1463, 62);
            Rectangle screen = new Rectangle(0, 0, 1463, 823);
            Rectangle[] occupied = new Rectangle[]
            {
                new Rectangle(0, 761, 28, 62), new Rectangle(28, 761, 28, 62),
                new Rectangle(1072, 761, 391, 62), new Rectangle(1456, 761, 7, 62),
                new Rectangle(1432, 761, 24, 62), new Rectangle(1360, 761, 72, 62),
                new Rectangle(1072, 761, 288, 62)
            };
            int[] scales = new int[] { 90, 100, 110, 125, 150 };
            foreach (int scale in scales)
            {
                CheckCase("DPI96 " + scale + "%", 96, scale, AppBarEdge.Bottom, taskbar, screen, occupied, true, 0, 0, 2);
            }
        }

        private static void TestDpiMatrix()
        {
            int[] dpis = new int[] { 96, 120, 144, 168, 192 };
            int[] scales = new int[] { 90, 100, 110, 125, 150 };
            foreach (int dpi in dpis)
            {
                int thickness = dpi == 120 ? 101 : (int)Math.Round(62D * dpi / 96D);
                int screenWidth = 2560;
                int screenHeight = 1440;

                Rectangle horizontal = new Rectangle(0, screenHeight - thickness, screenWidth, thickness);
                Rectangle horizontalScreen = new Rectangle(0, 0, screenWidth, screenHeight);
                Rectangle[] horizontalOccupied = new Rectangle[]
                {
                    new Rectangle(0, horizontal.Top, 68, thickness),
                    new Rectangle(68, horizontal.Top, 50, thickness),
                    new Rectangle(screenWidth - 279, horizontal.Top, 279, thickness),
                    new Rectangle(screenWidth - 279, horizontal.Top, 150, thickness),
                    new Rectangle(screenWidth - 129, horizontal.Top, 90, thickness),
                    new Rectangle(screenWidth - 39, horizontal.Top, 30, thickness),
                    new Rectangle(screenWidth - 9, horizontal.Top, 9, thickness)
                };

                Rectangle vertical = new Rectangle(0, 0, thickness, screenHeight);
                Rectangle verticalScreen = new Rectangle(0, 0, screenWidth, screenHeight);
                Rectangle[] verticalOccupied = new Rectangle[]
                {
                    new Rectangle(0, 0, thickness, 68),
                    new Rectangle(0, 68, thickness, 50),
                    new Rectangle(0, screenHeight - 279, thickness, 279),
                    new Rectangle(0, screenHeight - 279, thickness, 150),
                    new Rectangle(0, screenHeight - 129, thickness, 90),
                    new Rectangle(0, screenHeight - 39, thickness, 30),
                    new Rectangle(0, screenHeight - 9, thickness, 9)
                };

                foreach (int scale in scales)
                {
                    CheckCase("DPI" + dpi + " horizontal " + scale + "%", dpi, scale, AppBarEdge.Bottom,
                        horizontal, horizontalScreen, horizontalOccupied, true, 0, 0, 0);
                    CheckCase("DPI" + dpi + " vertikal " + scale + "%", dpi, scale, AppBarEdge.Left,
                        vertical, verticalScreen, verticalOccupied, true, 0, 0, 0);
                }
            }
        }

        private static void TestNarrowTaskbarStillRejected()
        {
            Rectangle taskbar96 = new Rectangle(0, 761, 100, 62);
            Rectangle[] occupied96 = new Rectangle[] { new Rectangle(50, 761, 50, 62) };
            CheckCase("schmal DPI96 100%", 96, 100, AppBarEdge.Bottom, taskbar96,
                new Rectangle(0, 0, 1463, 823), occupied96, false, 0, 0, 2);

            Rectangle taskbar120 = new Rectangle(0, 1339, 120, 101);
            Rectangle[] occupied120 = new Rectangle[] { new Rectangle(60, 1339, 60, 101) };
            CheckCase("schmal DPI120 100%", 120, 100, AppBarEdge.Bottom, taskbar120,
                new Rectangle(0, 0, 2560, 1440), occupied120, false, 0, 0, 3);
        }

        private static void CheckCase(
            string label,
            int dpi,
            int scale,
            AppBarEdge edge,
            Rectangle taskbar,
            Rectangle screen,
            Rectangle[] occupied,
            bool expectPlaced,
            int expectedWidth,
            int expectedHeight,
            int expectedInset)
        {
            checks++;
            MonitorSettings settings = new MonitorSettings(
                MonitorSettings.AutomaticAdapterId, "Testadapter", 0D, 0D, 0D,
                true, true, 0, "de", false, 0, 0, scale, "08",
                PopupDisplayMode.Standard, PopupSectionMode.Both,
                true, true, false, PopupSectionMode.RightOnly);

            TrafficPopupForm form = new TrafficPopupForm(settings);
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-4000, -4000);
            try
            {
                typeof(TrafficPopupForm).GetField("currentDpi", Inst).SetValue(form, dpi);

                TaskbarIntegrationSnapshot snapshot = new TaskbarIntegrationSnapshot();
                snapshot.TaskbarHandle = IntPtr.Zero;
                snapshot.TaskbarZOrderAnchorHandle = IntPtr.Zero;
                snapshot.Edge = edge;
                snapshot.Bounds = taskbar;
                snapshot.ScreenBounds = screen;
                snapshot.OccupiedBounds = occupied;
                snapshot.AutoHide = false;
                snapshot.IsHidden = false;
                snapshot.UsesCustomTaskListHeuristic = true;

                typeof(TrafficPopupForm).GetMethod("AttachTaskbarSnapshot", Inst).Invoke(form, new object[] { snapshot });

                int inset = (int)typeof(TrafficPopupForm).GetMethod("GetTaskbarInsetThickness", Inst).Invoke(form, null);
                Rectangle usable = Rectangle.Inflate(taskbar, -inset, -inset);
                MethodInfo tryGet = typeof(TrafficPopupForm).GetMethod("TryGetTaskbarPlacementBoundsWithCompactFallback", Inst);
                object[] args = new object[] { snapshot, null };
                bool placed = (bool)tryGet.Invoke(form, args);
                Rectangle bounds = args[1] is Rectangle ? (Rectangle)args[1] : Rectangle.Empty;

                bool ok = placed == expectPlaced;
                if (ok && expectPlaced)
                {
                    ok = usable.Contains(bounds)
                        && bounds.Width <= usable.Width
                        && bounds.Height <= usable.Height;
                }

                if (expectedInset > 0 && inset != expectedInset)
                {
                    ok = false;
                }

                if (expectedWidth > 0 && expectedHeight > 0 &&
                    (form.ClientSize.Width != expectedWidth || form.ClientSize.Height != expectedHeight))
                {
                    ok = false;
                }

                if (!ok)
                {
                    failures++;
                }

                Console.WriteLine(string.Format(
                    "{0} {1,-30} DPI={2,3} Scale={3,3}% ClientSize={4}x{5} inset={6} usableH={7} platziert={8} bounds={9},{10},{11},{12}",
                    ok ? "OK  " : "FAIL",
                    label,
                    dpi,
                    scale,
                    form.ClientSize.Width,
                    form.ClientSize.Height,
                    inset,
                    usable.Height,
                    placed,
                    bounds.Left,
                    bounds.Top,
                    bounds.Width,
                    bounds.Height));
            }
            finally
            {
                form.Dispose();
            }
        }
    }
}
