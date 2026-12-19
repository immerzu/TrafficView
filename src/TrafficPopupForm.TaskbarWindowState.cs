using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficPopupForm
    {
        private void HideForTaskbarIntegrationCondition()
        {
            if (!this.Visible)
            {
                return;
            }

            this.taskbarIntegrationVisibilityChange = true;
            try
            {
                base.Hide();
            }
            finally
            {
                this.taskbarIntegrationVisibilityChange = false;
            }
        }

        private void ShowAtTaskbarPlacement(Rectangle placementBounds, bool activateWindow)
        {
            bool wasVisible = this.Visible;
            bool locationChanged = this.Location != placementBounds.Location;
            bool windowStateChanged = this.WindowState != FormWindowState.Normal;
            bool needsLocalZOrderRepair = this.ShouldUseTaskbarLocalZOrder() &&
                (!wasVisible || windowStateChanged || this.taskbarLocalZOrderRepairPending);

            if (locationChanged)
            {
                this.Location = placementBounds.Location;
            }

            if (!wasVisible)
            {
                this.taskbarIntegrationVisibilityChange = true;
                try
                {
                    this.Show();
                }
                finally
                {
                    this.taskbarIntegrationVisibilityChange = false;
                }
            }

            if (windowStateChanged)
            {
                this.WindowState = FormWindowState.Normal;
            }

            if (this.ShouldUseGlobalTopMost())
            {
                this.EnsureTopMostPlacement(activateWindow);
            }
            else
            {
                this.ApplyWindowZOrderMode();
                this.EnsureTaskbarLocalFrontPlacement(needsLocalZOrderRepair);
            }

            this.RefreshVisualSurface();
        }

        private bool TryPreserveTaskbarPlacement(bool activateWindow, bool allowExpiredPlacement)
        {
            if (this.lastSuccessfulTaskbarPlacementBounds.Width <= 0 ||
                this.lastSuccessfulTaskbarPlacementBounds.Height <= 0)
            {
                return false;
            }

            if (!allowExpiredPlacement &&
                (DateTime.UtcNow - this.lastSuccessfulTaskbarPlacementUtc).TotalMilliseconds > TaskbarTransientFailureGraceMs)
            {
                return false;
            }

            Rectangle currentBounds = this.GetCurrentPopupScreenBounds();
            if (!activateWindow &&
                this.Visible &&
                this.WindowState == FormWindowState.Normal &&
                currentBounds == this.lastSuccessfulTaskbarPlacementBounds &&
                this.IsDesktopShellForegroundWindow())
            {
                this.lastDesktopShellForegroundUtc = DateTime.UtcNow;
                if (this.taskbarLocalZOrderRepairPending)
                {
                    this.EnsurePassiveTaskbarPresence();
                }

                return true;
            }

            if (this.TryHandleFirstTaskbarRefreshAfterDesktop(this.lastSuccessfulTaskbarPlacementBounds, activateWindow))
            {
                return true;
            }

            this.ShowAtTaskbarPlacement(this.lastSuccessfulTaskbarPlacementBounds, activateWindow);
            return true;
        }

        private void ShowNoSpaceMessageIfNeeded(bool requestedByUser)
        {
            if (this.taskbarNoSpaceMessageVisible)
            {
                return;
            }

            if (!requestedByUser &&
                this.taskbarNoSpaceMessageShown &&
                (DateTime.UtcNow - this.lastNoSpaceMessageUtc).TotalMilliseconds < NoSpaceMessageCooldownMs)
            {
                return;
            }

            this.taskbarNoSpaceMessageShown = true;
            this.lastNoSpaceMessageUtc = DateTime.UtcNow;
            this.taskbarNoSpaceMessageVisible = true;
            this.LogTaskbarNoSpaceDiagnostics(requestedByUser);
            try
            {
                if (requestedByUser)
                {
                    MessageBox.Show(
                        UiLanguage.Get("Taskbar.NoSpace", "Kein Platz auf der Taskleiste"),
                        "TrafficView",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                }
                else
                {
                    // Automatischer Timer-Pfad: niemals modal blockieren. Der Kontext
                    // zeigt einen Balloon und deaktiviert die Integration.
                    AppLog.WarnOnce(
                        "taskbar-no-space-automatic",
                        "Kein Platz auf der Taskleiste; die Taskleisten-Integration wird deaktiviert.");
                }

                EventHandler handler = this.TaskbarIntegrationNoSpaceAcknowledged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
            finally
            {
                this.taskbarNoSpaceMessageVisible = false;
            }
        }

        // Diagnose einer Ablehnung ("Kein Platz"): Version, Einstellungen und Geometrie,
        // keine Netzwerk- oder Verbrauchsdaten. WarnOnce drosselt je Schluessel
        // (Pfad, Skalierung, Groesse, Taskbar) auf einen Eintrag je Lauf.
        private void LogTaskbarNoSpaceDiagnostics(bool requestedByUser)
        {
            try
            {
                TaskbarIntegrationSnapshot snapshot = this.activeTaskbarSnapshot;
                Version assemblyVersion = typeof(TrafficPopupForm).Assembly.GetName().Version;
                string version = assemblyVersion != null ? assemblyVersion.ToString() : "?";
                int popupScale = this.settings != null ? this.settings.PopupScalePercent : 0;
                string skin = this.settings != null && !string.IsNullOrEmpty(this.settings.PanelSkinId)
                    ? this.settings.PanelSkinId
                    : "?";
                string client = this.ClientSize.Width + "x" + this.ClientSize.Height;
                string path = requestedByUser ? "user" : "auto";
                string prefix = "Kein Platz auf der Taskleiste (Diagnose): Version=" + version
                    + "; PopupScale=" + popupScale + "%"
                    + "; ClientSize=" + client
                    + "; DPI=" + this.currentDpi
                    + "; Skin=" + skin
                    + "; Path=" + path;
                if (snapshot == null)
                {
                    AppLog.WarnOnce(
                        "taskbar-no-space-diag-" + path + "-" + popupScale + "-" + client + "-nosnapshot",
                        prefix + "; Taskbar=kein Snapshot");
                    return;
                }

                int inset = this.ScaleValue(TaskbarInsetThickness);
                int margin = this.ScaleValue(TaskbarPlacementMargin);
                int probe = this.ScaleValue(TaskbarProtectedEdgeProbe);
                Rectangle usable = Rectangle.Inflate(snapshot.Bounds, -inset, -inset);
                Rectangle protectedEdge = Rectangle.Empty;
                bool hasProtected = this.TryGetTaskbarProtectedEdgeBounds(snapshot, usable, out protectedEdge);
                int popupWidth = this.ClientSize.Width;
                int popupHeight = this.ClientSize.Height;
                int rightLimit = 0;
                int bottomLimit = 0;
                int placementX;
                int placementY;
                if (snapshot.IsVertical)
                {
                    bottomLimit = hasProtected && !protectedEdge.IsEmpty
                        ? Math.Min(usable.Bottom, protectedEdge.Top)
                        : usable.Bottom;
                    placementY = bottomLimit - popupHeight - margin;
                    placementX = usable.Left + Math.Max(0, (usable.Width - popupWidth) / 2);
                }
                else
                {
                    rightLimit = hasProtected && !protectedEdge.IsEmpty
                        ? Math.Min(usable.Right, protectedEdge.Left)
                        : usable.Right;
                    placementX = rightLimit - popupWidth - margin;
                    placementY = usable.Top + Math.Max(0, (usable.Height - popupHeight) / 2);
                }

                Rectangle placement = new Rectangle(placementX, placementY, popupWidth, popupHeight);
                bool contains = usable.Contains(placement);
                bool fitsEdge = snapshot.IsVertical
                    ? placementY >= usable.Top + margin
                    : placementX >= usable.Left + margin;

                Rectangle[] occupiedBounds = snapshot.OccupiedBounds ?? new Rectangle[0];
                StringBuilder occupied = new StringBuilder();
                for (int i = 0; i < occupiedBounds.Length; i++)
                {
                    if (i > 0)
                    {
                        occupied.Append(';');
                    }

                    occupied.Append(FormatDiagnosticRectangle(occupiedBounds[i]));
                }

                string key = "taskbar-no-space-diag-" + path + "-" + popupScale + "-" + client + "-" + snapshot.Edge
                    + "-" + snapshot.Bounds.Width + "x" + snapshot.Bounds.Height + "-" + occupiedBounds.Length;
                AppLog.WarnOnce(
                    key,
                    prefix
                        + "; Taskbar=" + FormatDiagnosticRectangle(snapshot.Bounds)
                        + "; Edge=" + snapshot.Edge
                        + "; IsHidden=" + snapshot.IsHidden
                        + "; usable=" + FormatDiagnosticRectangle(usable)
                        + "; inset=" + inset
                        + "; Occupied=" + occupiedBounds.Length + "[" + occupied + "]"
                        + "; protectedEdge=" + (hasProtected ? FormatDiagnosticRectangle(protectedEdge) : "none")
                        + "; probe=" + probe
                        + "; rightLimit=" + rightLimit
                        + "; bottomLimit=" + bottomLimit
                        + "; placementX=" + placementX
                        + "; placementY=" + placementY
                        + "; placement=" + FormatDiagnosticRectangle(placement)
                        + "; contains=" + contains
                        + "; fitsEdge=" + fitsEdge);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "taskbar-no-space-diag-failed",
                    "Die Diagnose der Taskleisten-Ablehnung konnte nicht geschrieben werden.",
                    ex);
            }
        }

        private static string FormatDiagnosticRectangle(Rectangle rectangle)
        {
            return rectangle.Left + "," + rectangle.Top + "," + rectangle.Width + "," + rectangle.Height;
        }

        public new void Hide()
        {
            this.taskbarIntegrationDisplayRequested = false;
            base.Hide();
        }

        private void EnsureTopMostPlacement(bool activateWindow)
        {
            if (!this.ShouldUseGlobalTopMost())
            {
                this.ApplyWindowZOrderMode();
                return;
            }

            if (!this.IsHandleCreated || this.IsTopMostEnforcementPaused)
            {
                return;
            }

            if (!this.TopMost)
            {
                this.TopMost = true;
            }

            uint flags = SwpNoMove | SwpNoSize | SwpNoOwnerZOrder | SwpNoSendChanging;
            if (!this.Visible)
            {
                flags |= SwpShowWindow;
            }
            else
            {
                flags |= SwpNoRedraw;
            }
            if (!activateWindow)
            {
                flags |= SwpNoActivate;
            }

            if (!SetWindowPos(this.Handle, HwndTopMost, this.Left, this.Top, this.Width, this.Height, flags))
            {
                AppLog.WarnOnce(
                    "overlay-topmost-setwindowpos",
                    string.Format(
                        "SetWindowPos failed while enforcing top-most overlay placement. Win32={0}",
                        Marshal.GetLastWin32Error()));
            }

            if (activateWindow)
            {
                this.TryActivatePopupWindow();
            }
        }

        private Rectangle GetCurrentPopupScreenBounds()
        {
            return new Rectangle(this.Location, this.Size);
        }

        private void ApplyTaskbarHostBinding(IntPtr hostHandle)
        {
            this.taskbarIntegrationHostHandle = hostHandle;
        }
    }
}
