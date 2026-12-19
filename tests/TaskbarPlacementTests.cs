using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace TrafficView
{
    /// <summary>
    /// Regressionstest TV-TASKBAR-001: Bei aktiver Taskleistenintegration muss das Overlay
    /// auch bei Popup-Skalierung 110/125/150 % in die nutzbare Taskleistenhoehe passen.
    /// Simulierte Taskleiste mit den echten Massen des Hauptrechners (Win11, DPI 96,
    /// 1463x823, Taskleiste 62 px hoch, Tray ab x=1072).
    /// </summary>
    internal static class TaskbarPlacementTests
    {
        private const BindingFlags Inst = BindingFlags.NonPublic | BindingFlags.Instance;
        private static int failures;

        [STAThread]
        private static int Main()
        {
            try
            {
                Application.EnableVisualStyles();
                TestPlacementWithSimulatedTaskbar();
            }
            catch (Exception ex)
            {
                failures++;
                Console.WriteLine("FAIL  unerwartete Ausnahme: " + ex);
            }

            Console.WriteLine(failures == 0 ? "Taskbar placement tests passed." : failures + " Taskbar placement test(s) failed.");
            return failures == 0 ? 0 : 1;
        }

        private static void TestPlacementWithSimulatedTaskbar()
        {
            Rectangle taskbar = new Rectangle(0, 761, 1463, 62);
            Rectangle screen = new Rectangle(0, 0, 1463, 823);
            Rectangle[] occupied = new Rectangle[]
            {
                new Rectangle(0, 761, 28, 62),      // Start
                new Rectangle(28, 761, 28, 62),     // Suche
                new Rectangle(1072, 761, 391, 62),  // TrayNotifyWnd
                new Rectangle(1456, 761, 7, 62),    // Desktop anzeigen
                new Rectangle(1432, 761, 24, 62),   // Info-Center
                new Rectangle(1360, 761, 72, 62),   // Uhr
                new Rectangle(1072, 761, 288, 62)   // Tray-Toolbar
            };
            int[] scales = new int[] { 90, 100, 110, 125, 150 };
            foreach (int scale in scales)
            {
                CheckScale(scale, taskbar, screen, occupied);
            }
        }

        private static void CheckScale(int scale, Rectangle taskbar, Rectangle screen, Rectangle[] occupied)
        {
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
                typeof(TrafficPopupForm).GetField("currentDpi", Inst).SetValue(form, 96);
                TaskbarIntegrationSnapshot snapshot = new TaskbarIntegrationSnapshot();
                snapshot.TaskbarHandle = IntPtr.Zero;
                snapshot.TaskbarZOrderAnchorHandle = IntPtr.Zero;
                snapshot.Edge = AppBarEdge.Bottom;
                snapshot.Bounds = taskbar;
                snapshot.ScreenBounds = screen;
                snapshot.OccupiedBounds = occupied;
                snapshot.AutoHide = false;
                snapshot.IsHidden = false;
                snapshot.UsesCustomTaskListHeuristic = true;

                MethodInfo attach = typeof(TrafficPopupForm).GetMethod("AttachTaskbarSnapshot", Inst);
                attach.Invoke(form, new object[] { snapshot });

                MethodInfo tryGet = typeof(TrafficPopupForm).GetMethod("TryGetTaskbarPlacementBoundsWithCompactFallback", Inst);
                object[] args = new object[] { snapshot, null };
                bool placed = (bool)tryGet.Invoke(form, args);
                Rectangle bounds = args[1] is Rectangle ? (Rectangle)args[1] : Rectangle.Empty;
                Rectangle usable = Rectangle.Inflate(taskbar, -2, -2);

                Console.WriteLine(string.Format(
                    "Scale {0,3}%: ClientSize={1}x{2} usableHoehe={3} platziert={4} bounds={5},{6},{7},{8}",
                    scale,
                    form.ClientSize.Width,
                    form.ClientSize.Height,
                    usable.Height,
                    placed,
                    bounds.Left,
                    bounds.Top,
                    bounds.Width,
                    bounds.Height));

                if (!placed)
                {
                    failures++;
                    Console.WriteLine("FAIL  Skalierung " + scale + "%: keine Platzierung (erwartet: passt in die Taskleiste).");
                    return;
                }

                if (!usable.Contains(bounds) || bounds.Height > usable.Height)
                {
                    failures++;
                    Console.WriteLine("FAIL  Skalierung " + scale + "%: Platzierung ragt ueber die nutzbare Taskleiste hinaus.");
                }

                if (form.ClientSize.Height > usable.Height)
                {
                    failures++;
                    Console.WriteLine("FAIL  Skalierung " + scale + "%: Overlay-Hoehe groesser als nutzbare Taskleistenhoehe.");
                }
            }
            finally
            {
                form.Dispose();
            }
        }
    }
}
