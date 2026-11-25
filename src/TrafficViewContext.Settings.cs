using System;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private bool settingsSaveFailureShown;

        private void TransparencyItem_Click(object sender, EventArgs e)
        {
            int originalTransparencyPercent = this.settings.TransparencyPercent;
            DialogResult result = DialogResult.Cancel;

            using (TransparencyForm transparencyForm = new TransparencyForm(
                this.settings.TransparencyPercent,
                this.PreviewTransparencySetting))
            {
                bool pausePopupTopMost = this.popupForm.Visible;
                if (pausePopupTopMost)
                {
                    this.popupForm.SuspendTopMostEnforcement();
                }

                try
                {
                    result = transparencyForm.ShowDialog(this.HasUsablePopupForm() ? (IWin32Window)this.popupForm : null);
                }
                finally
                {
                    if (pausePopupTopMost)
                    {
                        this.popupForm.ResumeTopMostEnforcement(false);
                    }
                }

                if (this.popupForm.Visible)
                {
                    this.popupForm.BringToFrontOnly();
                }

                if (result == DialogResult.OK)
                {
                    // Erst "Speichern" schreibt die Einstellung; die Vorschau bleibt im Speicher.
                    this.ApplyTransparencySetting(transparencyForm.SelectedTransparencyPercent);
                }
                else if (this.settings.TransparencyPercent != originalTransparencyPercent)
                {
                    this.PreviewTransparencySetting(originalTransparencyPercent);
                }
            }
        }

        private void PreviewTransparencySetting(int transparencyPercent)
        {
            this.settings = this.settings.WithTransparencyPercent(transparencyPercent);
            this.popupForm.ApplySettings(this.settings);
            this.UpdateMenuState();
        }

        private void ApplyTransparencySetting(int transparencyPercent)
        {
            this.PreviewTransparencySetting(transparencyPercent);
            this.PersistSettings();
        }

        private void PersistSettings()
        {
            if (this.settings.Save())
            {
                return;
            }

            if (this.settingsSaveFailureShown)
            {
                return;
            }

            this.settingsSaveFailureShown = true;

            try
            {
                MessageBox.Show(
                    UiLanguage.Get(
                        "Settings.SaveFailed",
                        "Die Einstellungen konnten nicht gespeichert werden. Bitte Schreibrechte und freien Speicherplatz prüfen."),
                    UiLanguage.Get("Settings.SaveFailedTitle", "TrafficView"),
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "trafficview-settings-save-warning-failed",
                    "Der Hinweis auf das fehlgeschlagene Speichern konnte nicht angezeigt werden.",
                    ex);
            }
        }

        private void PopupScaleMenuItem_Click(object sender, EventArgs e)
        {
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            if (item == null || item.Tag == null)
            {
                return;
            }

            int popupScalePercent;
            if (!int.TryParse(item.Tag.ToString(), out popupScalePercent))
            {
                return;
            }

            this.ApplyPopupScalePercent(popupScalePercent);
        }

        private void DisplayModeMenuItem_Click(object sender, EventArgs e)
        {
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            if (item == null || !(item.Tag is PopupDisplayMode))
            {
                return;
            }

            PopupDisplayMode popupDisplayMode = (PopupDisplayMode)item.Tag;
            if (this.settings.PopupDisplayMode == popupDisplayMode)
            {
                return;
            }

            this.settings = this.settings.WithPopupDisplayMode(popupDisplayMode);
            this.PersistSettings();
            this.popupForm.ApplySettings(this.settings);
            this.UpdateMenuState();
        }

        private void SectionModeMenuItem_Click(object sender, EventArgs e)
        {
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            if (item == null || !(item.Tag is PopupSectionMode))
            {
                return;
            }

            PopupSectionMode popupSectionMode = (PopupSectionMode)item.Tag;
            if (this.GetCurrentPopupSectionModeSetting() == popupSectionMode)
            {
                return;
            }

            if (this.settings.TaskbarIntegrationEnabled)
            {
                this.popupForm.ClearTaskbarDefaultSectionModeOverride();
                this.ApplyTaskbarPopupSectionMode(popupSectionMode);
            }
            else
            {
                this.settings = this.settings.WithPopupSectionMode(popupSectionMode);
                this.PersistSettings();
                this.popupForm.ApplySettings(this.settings);
                this.UpdateMenuState();
            }

            if (this.popupForm.Visible)
            {
                if (!this.settings.TaskbarIntegrationEnabled)
                {
                    this.settings = this.settings.WithPopupLocation(this.popupForm.Location);
                    this.PersistSettings();
                }
                this.popupForm.BringToFrontOnly();
            }

            this.UpdateMenuState();
        }

        private void RotatingGlossItem_Click(object sender, EventArgs e)
        {
            bool nextValue = !this.settings.RotatingMeterGlossEnabled;
            this.settings = this.settings.WithRotatingMeterGlossEnabled(nextValue);
            this.PersistSettings();
            this.popupForm.ApplySettings(this.settings);
            this.UpdateMenuState();
        }

        private void ActivityBorderGlowItem_Click(object sender, EventArgs e)
        {
            bool nextValue = !this.settings.ActivityBorderGlowEnabled;
            this.settings = this.settings.WithActivityBorderGlowEnabled(nextValue);
            this.PersistSettings();
            this.popupForm.ApplySettings(this.settings);
            this.UpdateMenuState();
        }

        private void TaskbarIntegrationMenuItem_Click(object sender, EventArgs e)
        {
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            if (item == null || !(item.Tag is bool))
            {
                return;
            }

            bool enableTaskbarIntegration = (bool)item.Tag;
            this.SetTaskbarIntegrationEnabled(enableTaskbarIntegration);
        }

        private void PopupForm_TaskbarIntegrationNoSpaceAcknowledged(object sender, EventArgs e)
        {
            this.SetTaskbarIntegrationEnabled(false, true);

            try
            {
                this.notifyIcon.BalloonTipTitle = "TrafficView";
                this.notifyIcon.BalloonTipText = UiLanguage.Get(
                    "Taskbar.NoSpace",
                    "Kein Platz auf der Taskleiste");
                this.notifyIcon.BalloonTipIcon = ToolTipIcon.Info;
                this.notifyIcon.ShowBalloonTip(5000);
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "taskbar-no-space-balloon-failed",
                    "Der Hinweis auf den fehlenden Platz auf der Taskleiste konnte nicht angezeigt werden.",
                    ex);
            }
        }

        private void PopupForm_TaskbarSectionModeChangeRequested(object sender, TaskbarSectionModeChangeRequestedEventArgs e)
        {
            if (e == null ||
                this.settings == null ||
                !this.settings.TaskbarIntegrationEnabled)
            {
                return;
            }

            this.ApplyTaskbarPopupSectionMode(e.PopupSectionMode);
        }

        private void ApplyTaskbarPopupSectionMode(PopupSectionMode popupSectionMode)
        {
            if (this.settings == null)
            {
                return;
            }

            if (this.settings.TaskbarPopupSectionMode == popupSectionMode)
            {
                return;
            }

            this.settings = this.settings.WithTaskbarPopupSectionMode(popupSectionMode);
            this.PersistSettings();
            this.popupForm.ApplySettings(this.settings);
            this.UpdateMenuState();
        }

        private void SetTaskbarIntegrationEnabled(bool enableTaskbarIntegration)
        {
            this.SetTaskbarIntegrationEnabled(enableTaskbarIntegration, true);
        }

        private void SetTaskbarIntegrationEnabled(bool enableTaskbarIntegration, bool restorePopupAfterChange)
        {
            if (this.settings.TaskbarIntegrationEnabled == enableTaskbarIntegration)
            {
                return;
            }

            if (enableTaskbarIntegration)
            {
                this.popupForm.ClearTaskbarIntegrationPreferredLocation();
            }

            this.settings = this.settings.WithTaskbarIntegrationEnabled(enableTaskbarIntegration);
            this.PersistSettings();
            this.popupForm.ApplySettings(this.settings);

            if (restorePopupAfterChange &&
                (this.popupForm.Visible || this.popupForm.HasDeferredVisibilityRequest))
            {
                this.ShowPopupAtPreferredOrSavedLocation(null, false);
            }

            this.UpdateMenuState();
        }

        private void ApplyPopupScalePercent(int popupScalePercent)
        {
            if (this.settings.PopupScalePercent == popupScalePercent)
            {
                return;
            }

            this.settings = this.settings.WithPopupScalePercent(popupScalePercent);
            this.popupForm.ApplySettings(this.settings);

            if (this.popupForm.Visible)
            {
                if (!this.settings.TaskbarIntegrationEnabled)
                {
                    this.settings = this.settings.WithPopupLocation(this.popupForm.Location);
                }
                this.popupForm.BringToFrontOnly();
            }

            this.PersistSettings();
            this.UpdateMenuState();
        }

        private void LanguageMenuItem_Click(object sender, EventArgs e)
        {
            ToolStripMenuItem item = sender as ToolStripMenuItem;
            string languageCode = item != null ? item.Tag as string : null;
            if (string.IsNullOrEmpty(languageCode))
            {
                return;
            }

            this.settings = this.settings
                .WithLanguageCode(languageCode)
                .WithInitialLanguagePromptHandled(true);
            this.PersistSettings();
            UiLanguage.SetLanguage(this.settings.LanguageCode);
            this.popupForm.ApplySettings(this.settings);
            this.UpdateMenuState();
        }

        private string GetPopupDisplayModeDisplayName(PopupDisplayMode popupDisplayMode)
        {
            switch (popupDisplayMode)
            {
                case PopupDisplayMode.MiniGraph:
                    return UiLanguage.Get("Menu.DisplayModeMiniGraph", "MiniGraph");
                case PopupDisplayMode.MiniSoft:
                    return UiLanguage.Get("Menu.DisplayModeMiniSoft", "MiniSoft");
                case PopupDisplayMode.Simple:
                    return UiLanguage.Get("Menu.DisplayModeSimple", "Simple");
                case PopupDisplayMode.SimpleBlue:
                    return UiLanguage.Get("Menu.DisplayModeSimpleBlue", "Simple blue");
                default:
                    return UiLanguage.Get("Menu.DisplayModeStandard", "Standard");
            }
        }

        private string GetPopupSectionModeDisplayName(PopupSectionMode popupSectionMode)
        {
            switch (popupSectionMode)
            {
                case PopupSectionMode.LeftOnly:
                    return UiLanguage.Get("Menu.SectionModeLeftOnly", "Nur links");
                case PopupSectionMode.RightOnly:
                    return UiLanguage.Get("Menu.SectionModeRightOnly", "Nur rechts");
                default:
                    return UiLanguage.Get("Menu.SectionModeBoth", "Beide Teile");
            }
        }

        private PopupSectionMode GetCurrentPopupSectionModeSetting()
        {
            if (this.settings == null)
            {
                return PopupSectionMode.Both;
            }

            return this.settings.TaskbarIntegrationEnabled
                ? this.settings.TaskbarPopupSectionMode
                : this.settings.PopupSectionMode;
        }
    }
}
