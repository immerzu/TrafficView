using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;

namespace TrafficView
{
    internal sealed class CalibrationForm : Form
    {
        private const int CalibrationDurationSeconds = 30;
        // Robustheitsgrenze fuer die gespeicherte Spitze: einzelne Bursts fallen heraus.
        private const double CalibrationPeakPercentile = 0.95D;

        private readonly ComboBox adapterComboBox;
        private readonly ProgressBar progressBar;
        private readonly Label statusLabel;
        private readonly Label infoLabel;
        private readonly Label speedtestHintLabel;
        private readonly Button startButton;
        private readonly Button saveAdapterButton;
        private readonly Button saveButton;
        private readonly Button cancelButton;
        private readonly LinkLabel speedtestNetLinkLabel;
        private readonly LinkLabel wieIstMeineIpLinkLabel;
        private readonly FlowLayoutPanel speedtestLinksPanel;
        private readonly Control calibrationLogoControl;
        private readonly TableLayoutPanel calibrationButtonPanel;
        private readonly TableLayoutPanel calibrationSpeedtestPanel;
        private readonly int calibrationButtonHorizontalPadding;
        private readonly int calibrationButtonVerticalPadding;
        private readonly int calibrationButtonHeightMinimum;
        private readonly int calibrationButtonHeightReserve;
        private readonly int calibrationButtonMinimumWidth;
        private readonly int calibrationButtonTextWidthReserve;
        private readonly int calibrationContentMinimumWidth;
        private readonly int calibrationDialogWidthReserve;
        private readonly int calibrationDialogHeightReserve;
        private readonly int calibrationFooterWrapMinimumWidth;
        private readonly int calibrationFooterContentMinimumWidth;
        private readonly int calibrationFooterLinkSpacing;
        private readonly int calibrationFooterLogoHeight;
        private readonly int calibrationFooterLogoMinimumWidth;
        private readonly int calibrationFooterLogoMaximumWidth;
        private readonly System.Windows.Forms.Timer calibrationTimer;
        private readonly TableLayoutPanel rootLayout;
        private readonly bool isInitialCalibrationRequired;
        private bool selectedAdapterAvailable = true;
        private MonitorSettings currentSettings;
        private MonitorSettings activeSettings;
        private readonly TrafficClassificationClient classificationClient;
        private TrafficClassificationSnapshot latestClassificationSnapshot;
        private bool calibrationMeasuring;
        private long calibrationEventsLostBaseline;
        private long calibrationLastInternetDownload;
        private long calibrationLastInternetUpload;
        private DateTime calibrationLastSampleUtc = DateTime.MinValue;
        private double peakBytesPerSecond;
        private double peakDownloadBytesPerSecond;
        private double peakUploadBytesPerSecond;
        private double currentDownloadBytesPerSecond;
        private double currentUploadBytesPerSecond;
        // Alle Sekundenwerte der laufenden Kalibration: Grundlage fuer das robuste
        // Perzentil, damit ein einzelner Burst die gespeicherte Spitze nicht verfaelscht.
        private readonly List<double> downloadSamples = new List<double>();
        private readonly List<double> uploadSamples = new List<double>();
        private readonly List<double> totalSamples = new List<double>();
        private int elapsedSeconds;
        private bool calibrationDialogSizeLocked;
        private bool allowClose;
        private readonly CancellationTokenSource calibrationCaptureCancellation = new CancellationTokenSource();

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int x,
            int y,
            int cx,
            int cy,
            uint uFlags);

        private const uint CalibrationSwpShowWindow = 0x0040;
        private static readonly IntPtr CalibrationHwndTopMost = new IntPtr(-1);

        public CalibrationForm(MonitorSettings settings, TrafficClassificationClient classification)
        {
            this.currentSettings = settings.Clone();
            // Kalibration ausschliesslich aus dem klassifizierten Internetverkehr (TV-CAL-001).
            this.classificationClient = classification;
            if (classification != null)
            {
                classification.SnapshotReceived += this.ClassificationSnapshotReceived;
            }
            this.SelectedSettings = null;
            this.isInitialCalibrationRequired = !this.currentSettings.InitialCalibrationPromptHandled;

            this.Text = UiLanguage.Get("Calibration.Title", "Kalibration");
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.ShowInTaskbar = false;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ControlBox = false;
            this.AutoScaleMode = AutoScaleMode.Font;
            this.Font = SystemFonts.MessageBoxFont;
            this.TopMost = false;
            this.AccessibleName = this.Text;
            this.AccessibleRole = AccessibleRole.Dialog;
            this.AutoScroll = false;
            int sectionSpacing = Math.Max(6, this.Font.Height - 6);
            int compactSpacing = Math.Max(4, this.Font.Height / 3);
            int progressBarHeight = Math.Max(14, this.Font.Height + 1);
            int buttonSpacing = Math.Max(6, compactSpacing + 1);
            int linkSpacing = Math.Max(6, compactSpacing + 1);
            int logoHeight = Math.Max(22, (this.Font.Height * 2) - 2);
            int horizontalPadding = Math.Max(18, this.Font.Height + 6);
            int verticalPadding = Math.Max(8, this.Font.Height - 2);
            int topPadding = Math.Max(1, verticalPadding - 7);
            int bottomPadding = Math.Max(0, verticalPadding - 10);
            int dialogHeightReserve = Math.Max(1, compactSpacing - 3);
            int contentMinimumHeight = Math.Max(116, this.Font.Height * 6);
            int baseContentWidth = Math.Max(548, this.Font.Height * 29);
            int contentMinimumWidth = Math.Max(440, this.Font.Height * 25);
            int baseClientWidth = Math.Max(620, (horizontalPadding * 2) + baseContentWidth);
            int baseClientHeight = Math.Max(152, dialogHeightReserve + topPadding + bottomPadding + contentMinimumHeight);
            int baseMinimumClientWidth = Math.Max(580, (horizontalPadding * 2) + contentMinimumWidth);
            int baseMinimumClientHeight = Math.Max(144, topPadding + bottomPadding + contentMinimumHeight);
            this.ClientSize = new Size(baseClientWidth, baseClientHeight);
            this.MinimumSize = new Size(baseMinimumClientWidth, baseMinimumClientHeight);
            this.calibrationButtonHorizontalPadding = Math.Max(8, compactSpacing + 2);
            this.calibrationButtonVerticalPadding = Math.Max(1, (compactSpacing / 2) - 1);
            this.calibrationButtonHeightMinimum = Math.Max(36, this.Font.Height + 14);
            this.calibrationButtonHeightReserve = Math.Max(16, (compactSpacing * 3) - 2);
            this.calibrationButtonMinimumWidth = Math.Max(96, (this.Font.Height * 5) + 24);
            this.calibrationButtonTextWidthReserve = Math.Max(12, compactSpacing * 3);
            this.calibrationContentMinimumWidth = contentMinimumWidth;
            this.calibrationDialogWidthReserve = Math.Max(10, horizontalPadding - sectionSpacing);
            this.calibrationDialogHeightReserve = dialogHeightReserve;
            this.calibrationFooterWrapMinimumWidth = Math.Max(340, this.Font.Height * 20);
            this.calibrationFooterContentMinimumWidth = Math.Max(250, this.Font.Height * 13);
            this.calibrationFooterLinkSpacing = linkSpacing;
            this.calibrationFooterLogoHeight = logoHeight;
            this.calibrationFooterLogoMinimumWidth = Math.Max(96, logoHeight + Math.Max(24, compactSpacing * 4));
            this.calibrationFooterLogoMaximumWidth = Math.Max(180, logoHeight * 3);
            int compactButtonHeight = this.GetCalibrationButtonHeight();

            this.rootLayout = new TableLayoutPanel();
            this.rootLayout.ColumnCount = 1;
            this.rootLayout.RowCount = 6;
            this.rootLayout.Dock = DockStyle.Fill;
            this.rootLayout.Padding = new Padding(horizontalPadding, topPadding, horizontalPadding, bottomPadding);
            this.rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            this.rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.Controls.Add(this.rootLayout);

            this.infoLabel = new Label();
            this.infoLabel.AutoSize = true;
            this.infoLabel.Dock = DockStyle.Fill;
            this.infoLabel.Margin = new Padding(0, 0, 0, Math.Max(2, compactSpacing - 2));
            this.infoLabel.Text = UiLanguage.Get(
                "Calibration.Info",
                "Wähle die Internetverbindung für Kalibration und Überwachung. Die Messung läuft ca. 30 Sekunden. Das Fenster bleibt bis zum Speichern oder Abbrechen geöffnet.");
            this.rootLayout.Controls.Add(this.infoLabel, 0, 0);

            TableLayoutPanel adapterLayout = new TableLayoutPanel();
            adapterLayout.ColumnCount = 1;
            adapterLayout.RowCount = 2;
            adapterLayout.Dock = DockStyle.Fill;
            adapterLayout.Margin = new Padding(0, 0, 0, Math.Max(2, compactSpacing - 2));
            adapterLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            adapterLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            adapterLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.Controls.Add(adapterLayout, 0, 1);

            Label adapterLabel = new Label();
            adapterLabel.AutoSize = true;
            adapterLabel.Dock = DockStyle.Fill;
            adapterLabel.Margin = new Padding(0, 0, 0, Math.Max(1, compactSpacing - 2));
            adapterLabel.Text = UiLanguage.Get("Calibration.AdapterLabel", "Internetverbindung");
            adapterLayout.Controls.Add(adapterLabel, 0, 0);

            this.adapterComboBox = new ComboBox();
            this.adapterComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            this.adapterComboBox.AccessibleName = UiLanguage.Get("Calibration.AdapterLabel", "Internetverbindung");
            this.adapterComboBox.AccessibleRole = AccessibleRole.ComboBox;
            this.adapterComboBox.Dock = DockStyle.Top;
            this.adapterComboBox.IntegralHeight = false;
            this.adapterComboBox.Margin = new Padding(0);
            this.adapterComboBox.MinimumSize = new Size(0, Math.Max(28, this.adapterComboBox.PreferredHeight + 4));
            this.adapterComboBox.SelectedIndexChanged += this.AdapterComboBox_SelectedIndexChanged;
            adapterLayout.Controls.Add(this.adapterComboBox, 0, 1);

            this.progressBar = new ProgressBar();
            this.progressBar.Dock = DockStyle.Top;
            this.progressBar.Margin = new Padding(0, 0, 0, Math.Max(1, compactSpacing - 2));
            this.progressBar.Height = progressBarHeight;
            this.progressBar.Minimum = 0;
            this.progressBar.Maximum = CalibrationDurationSeconds;
            this.rootLayout.Controls.Add(this.progressBar, 0, 2);

            this.statusLabel = new Label();
            this.statusLabel.AutoSize = true;
            this.statusLabel.Dock = DockStyle.Fill;
            this.statusLabel.Margin = new Padding(0, 0, 0, Math.Max(1, compactSpacing - 2));
            this.statusLabel.Text = UiLanguage.Get(
                "Calibration.ReadyStatus",
                "Bereit für die Kalibration. Bitte mit 'Starten' beginnen und später mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen.");
            this.statusLabel.MinimumSize = new Size(0, Math.Max(20, this.Font.Height + Math.Max(1, compactSpacing - 3)));
            this.rootLayout.Controls.Add(this.statusLabel, 0, 3);

            this.calibrationButtonPanel = new TableLayoutPanel();
            TableLayoutPanel buttonPanel = this.calibrationButtonPanel;
            buttonPanel.ColumnCount = 2;
            buttonPanel.RowCount = 2;
            buttonPanel.AutoSize = true;
            buttonPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            buttonPanel.Dock = DockStyle.None;
            buttonPanel.Anchor = AnchorStyles.Top;
            buttonPanel.Margin = new Padding(0);
            buttonPanel.GrowStyle = TableLayoutPanelGrowStyle.FixedSize;
            buttonPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            buttonPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            buttonPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.Controls.Add(buttonPanel, 0, 4);

            this.startButton = new Button();
            string startButtonText = UiLanguage.Get("Calibration.Start", "Starten");
            string remeasureButtonText = UiLanguage.Get("Calibration.Remeasure", "Neu messen");
            this.startButton.Text = startButtonText;
            this.startButton.Margin = new Padding(0, 0, 0, buttonSpacing);
            this.ConfigureDialogButton(this.startButton);
            this.startButton.Width = Math.Max(
                this.GetCalibrationButtonWidth(startButtonText),
                this.GetCalibrationButtonWidth(remeasureButtonText));
            this.startButton.Click += this.StartButton_Click;
            buttonPanel.Controls.Add(this.startButton, 1, 0);

            this.saveAdapterButton = new Button();
            this.saveAdapterButton.Text = UiLanguage.Get("Calibration.SaveAdapter", "Internetverbindung speichern");
            this.saveAdapterButton.Margin = new Padding(0, 0, buttonSpacing, buttonSpacing);
            this.ConfigureDialogButton(this.saveAdapterButton);
            this.saveAdapterButton.Click += this.SaveAdapterButton_Click;
            buttonPanel.Controls.Add(this.saveAdapterButton, 0, 0);

            this.saveButton = new Button();
            this.saveButton.Text = UiLanguage.Get("Calibration.Save", "Speichern");
            this.saveButton.Margin = new Padding(0, 0, buttonSpacing, 0);
            this.ConfigureDialogButton(this.saveButton);
            this.saveButton.Enabled = false;
            this.saveButton.Click += this.SaveButton_Click;
            buttonPanel.Controls.Add(this.saveButton, 0, 1);

            this.cancelButton = new Button();
            this.cancelButton.Text = UiLanguage.Get("Calibration.Cancel", "Abbrechen");
            this.cancelButton.Margin = new Padding(0);
            this.ConfigureDialogButton(this.cancelButton);
            this.cancelButton.Click += this.CancelButton_Click;
            buttonPanel.Controls.Add(this.cancelButton, 1, 1);

            int initialButtonPanelWidth = buttonPanel.GetPreferredSize(Size.Empty).Width;
            int initialClientWidth = Math.Max(
                this.ClientSize.Width,
                initialButtonPanelWidth + this.rootLayout.Padding.Horizontal + this.calibrationDialogWidthReserve);
            int initialMinimumClientWidth = Math.Max(
                baseMinimumClientWidth,
                initialButtonPanelWidth + this.rootLayout.Padding.Horizontal + this.calibrationDialogWidthReserve);
            this.ClientSize = new Size(initialClientWidth, this.ClientSize.Height);
            this.MinimumSize = this.SizeFromClientSize(
                new Size(initialMinimumClientWidth, Math.Max(baseMinimumClientHeight, this.ClientSize.Height)));

            this.calibrationSpeedtestPanel = new TableLayoutPanel();
            TableLayoutPanel speedtestPanel = this.calibrationSpeedtestPanel;
            speedtestPanel.AutoSize = true;
            speedtestPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            speedtestPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            speedtestPanel.Margin = new Padding(0, 0, 0, 0);
            speedtestPanel.ColumnCount = 2;
            speedtestPanel.RowCount = 2;
            speedtestPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            speedtestPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            speedtestPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            speedtestPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            this.rootLayout.Controls.Add(speedtestPanel, 0, 5);

            this.calibrationLogoControl = this.CreateCalibrationLogoControl(
                this.calibrationFooterLogoHeight,
                this.calibrationFooterLogoMinimumWidth,
                this.calibrationFooterLogoMaximumWidth);
            if (this.calibrationLogoControl != null)
            {
                this.calibrationLogoControl.Margin = new Padding(0, 0, Math.Max(4, compactSpacing - 2), 0);
                speedtestPanel.Controls.Add(this.calibrationLogoControl, 0, 0);
                speedtestPanel.SetRowSpan(this.calibrationLogoControl, 2);
            }

            this.speedtestHintLabel = new Label();
            this.speedtestHintLabel.AutoSize = true;
            this.speedtestHintLabel.Margin = new Padding(0, 0, 0, 0);
            this.speedtestHintLabel.TextAlign = ContentAlignment.MiddleLeft;
            this.speedtestHintLabel.Text = UiLanguage.Get(
                "Calibration.SpeedtestHint",
                "Zum Erzeugen von Datenverkehr kann ein Speedtest geöffnet werden:");
            speedtestPanel.Controls.Add(this.speedtestHintLabel, 1, 0);

            this.speedtestLinksPanel = new FlowLayoutPanel();
            this.speedtestLinksPanel.AutoSize = true;
            this.speedtestLinksPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            this.speedtestLinksPanel.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            this.speedtestLinksPanel.FlowDirection = FlowDirection.LeftToRight;
            this.speedtestLinksPanel.WrapContents = true;
            this.speedtestLinksPanel.Margin = new Padding(0);
            speedtestPanel.Controls.Add(this.speedtestLinksPanel, 1, 1);

            this.speedtestNetLinkLabel = new LinkLabel();
            this.speedtestNetLinkLabel.AutoSize = true;
            this.speedtestNetLinkLabel.Margin = new Padding(0, 0, this.calibrationFooterLinkSpacing, 0);
            this.speedtestNetLinkLabel.Text = UiLanguage.Get("Calibration.SpeedtestNet", "Speedtest.net öffnen");
            this.speedtestNetLinkLabel.Tag = "https://www.speedtest.net";
            this.speedtestNetLinkLabel.LinkClicked += this.SpeedtestLinkLabel_LinkClicked;
            this.speedtestLinksPanel.Controls.Add(this.speedtestNetLinkLabel);

            this.wieIstMeineIpLinkLabel = new LinkLabel();
            this.wieIstMeineIpLinkLabel.AutoSize = true;
            this.wieIstMeineIpLinkLabel.Margin = new Padding(0, 0, 0, 0);
            this.wieIstMeineIpLinkLabel.Text = UiLanguage.Get("Calibration.SpeedtestWieIstMeineIp", "wieistmeineip.de Speedtest öffnen");
            this.wieIstMeineIpLinkLabel.Tag = "https://www.wieistmeineip.de/speedtest/";
            this.wieIstMeineIpLinkLabel.LinkClicked += this.SpeedtestLinkLabel_LinkClicked;
            this.speedtestLinksPanel.Controls.Add(this.wieIstMeineIpLinkLabel);

            this.AcceptButton = this.startButton;
            this.CancelButton = this.cancelButton;

            this.calibrationTimer = new System.Windows.Forms.Timer();
            this.calibrationTimer.Interval = 1000;
            this.calibrationTimer.Tick += this.CalibrationTimer_Tick;

            this.LoadAdapterItems();
            this.UpdateAdapterAvailabilityUi();
            this.Load += this.CalibrationForm_Load;
            this.Shown += this.CalibrationForm_Shown;
        }

        public MonitorSettings SelectedSettings { get; private set; }
        public MonitorSettings SavedAdapterSettings { get; private set; }

        /// <summary>
        /// Ergebnis der letzten Messung. Wird erst mit "Speichern" zu <see cref="SelectedSettings"/>.
        /// </summary>
        private MonitorSettings calibratedSettings;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!this.allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.statusLabel.Text = this.saveButton.Enabled
                    ? UiLanguage.Get("Calibration.CloseHintDone", "Kalibration abgeschlossen. Bitte mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen.")
                    : UiLanguage.Get("Calibration.CloseHintWaiting", "Bitte 'Abbrechen' verwenden oder die Kalibration abschließen und mit 'Speichern' bestätigen.");
                return;
            }

            try
            {
                this.calibrationCaptureCancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            if (this.calibrationTimer.Enabled)
            {
                this.calibrationTimer.Stop();
            }

            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (this.classificationClient != null)
                {
                    this.classificationClient.SnapshotReceived -= this.ClassificationSnapshotReceived;
                }

                try
                {
                    this.calibrationCaptureCancellation.Cancel();
                }
                catch (ObjectDisposedException)
                {
                }

                this.calibrationCaptureCancellation.Dispose();

                if (this.calibrationTimer != null)
                {
                    this.calibrationTimer.Stop();
                    this.calibrationTimer.Tick -= this.CalibrationTimer_Tick;
                    this.calibrationTimer.Dispose();
                }
            }

            base.Dispose(disposing);
        }

        private void CalibrationForm_Load(object sender, EventArgs e)
        {
            this.AdjustDialogLayout();
            this.LockCalibrationDialogSize();
        }

        private void CalibrationForm_Shown(object sender, EventArgs e)
        {
            this.BringToFront();
            this.Activate();
            this.ActiveControl = this.startButton;
            SetForegroundWindow(this.Handle);
        }

        private void ConfigureDialogButton(Button button)
        {
            int compactButtonHeight = this.GetCalibrationButtonHeight();
            button.AutoSize = false;
            button.Dock = DockStyle.Fill;
            button.AccessibleName = button.Text;
            button.AccessibleRole = AccessibleRole.PushButton;
            button.Padding = new Padding(
                this.calibrationButtonHorizontalPadding,
                this.calibrationButtonVerticalPadding,
                this.calibrationButtonHorizontalPadding,
                this.calibrationButtonVerticalPadding);
            button.TextAlign = ContentAlignment.MiddleCenter;
            button.Width = this.GetCalibrationButtonWidth(button.Text);
            button.MinimumSize = new Size(0, compactButtonHeight);
            button.MaximumSize = new Size(int.MaxValue, compactButtonHeight);
            button.Height = compactButtonHeight;
        }

        private int GetCalibrationButtonHeight()
        {
            return Math.Max(this.calibrationButtonHeightMinimum, this.Font.Height + this.calibrationButtonHeightReserve);
        }

        private int GetCalibrationButtonWidth(string text)
        {
            Size textSize = TextRenderer.MeasureText(
                text ?? string.Empty,
                this.Font,
                new Size(int.MaxValue, int.MaxValue),
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            int horizontalPadding = this.calibrationButtonHorizontalPadding * 2;
            return Math.Max(this.calibrationButtonMinimumWidth, textSize.Width + horizontalPadding + this.calibrationButtonTextWidthReserve);
        }

        private Control CreateCalibrationLogoControl(int logoHeight, int minimumWidth, int maximumWidth)
        {
            Bitmap logoImage = AppStorage.TryLoadCompanyLogoImage();
            if (logoImage == null)
            {
                return null;
            }

            try
            {
                int logoWidth = Math.Max(minimumWidth, (int)Math.Round((double)logoImage.Width * logoHeight / Math.Max(1, logoImage.Height)));
                logoWidth = Math.Min(maximumWidth, logoWidth);

                Panel logoPanel = new Panel();
                logoPanel.Size = new Size(logoWidth, logoHeight);
                logoPanel.Margin = Padding.Empty;
                logoPanel.Padding = Padding.Empty;
                logoPanel.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                logoPanel.BackColor = Color.Transparent;

                PictureBox pictureBox = new PictureBox();
                pictureBox.Dock = DockStyle.Fill;
                pictureBox.Margin = Padding.Empty;
                pictureBox.Padding = Padding.Empty;
                pictureBox.TabStop = false;
                pictureBox.Image = logoImage;
                pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
                pictureBox.BackColor = Color.Transparent;
                logoPanel.Controls.Add(pictureBox);
                logoPanel.Disposed += delegate
                {
                    pictureBox.Image.Dispose();
                };

                return logoPanel;
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "calibration-logo-load-failed",
                    "Kalibrationslogo konnte nicht aufgebaut werden.",
                    ex);
                return null;
            }
        }

        private void SetCalibrationButtonText(Button button, string text)
        {
            if (button == null)
            {
                return;
            }

            button.Text = text ?? string.Empty;
            button.Width = Math.Max(button.Width, this.GetCalibrationButtonWidth(button.Text));
        }

        private void LockCalibrationDialogSize()
        {
            if (this.calibrationDialogSizeLocked)
            {
                return;
            }

            Size fixedSize = this.SizeFromClientSize(this.ClientSize);
            this.MinimumSize = fixedSize;
            this.MaximumSize = fixedSize;
            this.AutoScrollMinSize = Size.Empty;
            this.calibrationDialogSizeLocked = true;
        }

        private void SpeedtestLinkLabel_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            LinkLabel linkLabel = sender as LinkLabel;
            string targetUrl = linkLabel != null ? linkLabel.Tag as string : null;
            if (string.IsNullOrWhiteSpace(targetUrl))
            {
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(targetUrl)
                {
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                AppLog.WarnOnce(
                    "calibration-speedtest-open-failed-" + targetUrl,
                    string.Format("Speedtest-Link konnte nicht geöffnet werden: {0}", targetUrl),
                    ex);
            }
        }

        private void StartButton_Click(object sender, EventArgs e)
        {
            if (this.calibrationTimer.Enabled)
            {
                return;
            }

            if (!this.selectedAdapterAvailable)
            {
                this.UpdateAdapterAvailabilityUi();
                return;
            }

            AdapterListItem selectedItem = this.adapterComboBox.SelectedItem as AdapterListItem;
            string adapterId = string.Empty;
            string adapterName = string.Empty;

            if (selectedItem != null)
            {
                adapterId = selectedItem.Id;
                adapterName = selectedItem.Name;
            }

            this.activeSettings = new MonitorSettings(
                adapterId,
                adapterName,
                this.currentSettings.CalibrationPeakBytesPerSecond,
                this.currentSettings.CalibrationDownloadPeakBytesPerSecond,
                this.currentSettings.CalibrationUploadPeakBytesPerSecond,
                this.currentSettings.InitialCalibrationPromptHandled,
                this.currentSettings.InitialLanguagePromptHandled,
                this.currentSettings.TransparencyPercent,
                this.currentSettings.LanguageCode,
                this.currentSettings.HasSavedPopupLocation,
                this.currentSettings.PopupLocationX,
                this.currentSettings.PopupLocationY,
                this.currentSettings.PopupScalePercent,
                this.currentSettings.PanelSkinId,
                this.currentSettings.PopupDisplayMode,
                this.currentSettings.PopupSectionMode,
                this.currentSettings.RotatingMeterGlossEnabled,
                this.currentSettings.TaskbarIntegrationEnabled,
                this.currentSettings.ActivityBorderGlowEnabled,
                this.currentSettings.TaskbarPopupSectionMode);

            // Kalibration ausschliesslich aus klassifiziertem Internetverkehr. Bei manueller
            // Adapterauswahl muss der Adapter eindeutig sein, weil die Internetzaehler
            // mehrere physische Adapter zusammenfassen (TV-CAL-001).
            bool automaticAdapter = string.IsNullOrWhiteSpace(adapterId) ||
                string.Equals(adapterId, MonitorSettings.AutomaticAdapterId, StringComparison.OrdinalIgnoreCase);
            if (!automaticAdapter && CountActivePhysicalAdapters() > 1)
            {
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.MultipleAdapters",
                    "Mehrere aktive Netzwerkadapter - bitte nur einen Adapter aktiv lassen oder 'Automatisch' waehlen.");
                return;
            }

            this.calibrationMeasuring = false;
            this.latestClassificationSnapshot = null;
            this.calibrationLastSampleUtc = DateTime.MinValue;
            this.peakBytesPerSecond = 0D;
            this.peakDownloadBytesPerSecond = 0D;
            this.peakUploadBytesPerSecond = 0D;
            this.currentDownloadBytesPerSecond = 0D;
            this.currentUploadBytesPerSecond = 0D;
            this.downloadSamples.Clear();
            this.uploadSamples.Clear();
            this.totalSamples.Clear();
            this.elapsedSeconds = 0;
            this.SelectedSettings = null;
            this.calibratedSettings = null;
            this.allowClose = false;
            this.progressBar.Value = 0;
            this.statusLabel.Text = UiLanguage.Get("Calibration.RunningInitial", "Kalibration läuft... 0 / 30 s");
            this.startButton.Enabled = false;
            this.SetCalibrationButtonText(this.startButton, UiLanguage.Get("Calibration.Start", "Starten"));
            this.saveButton.Enabled = false;
            this.saveAdapterButton.Enabled = false;
            this.adapterComboBox.Enabled = false;
            this.AcceptButton = this.startButton;
            this.calibrationTimer.Start();
        }

        private void SaveAdapterButton_Click(object sender, EventArgs e)
        {
            if (!this.selectedAdapterAvailable)
            {
                this.UpdateAdapterAvailabilityUi();
                return;
            }

            this.currentSettings = this.CreateSettingsFromSelectedAdapter(
                this.currentSettings.CalibrationPeakBytesPerSecond,
                this.currentSettings.CalibrationDownloadPeakBytesPerSecond,
                this.currentSettings.CalibrationUploadPeakBytesPerSecond);
            try
            {
                if (!this.currentSettings.Save())
                {
                    throw new IOException("Speichern der Adapter-Auswahl fehlgeschlagen.");
                }
            }
            catch (Exception ex)
            {
                AppLog.Error("Die Adapter-Auswahl konnte nicht gespeichert werden.", ex);
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.SaveAdapterFailed",
                    "Die Internetverbindung konnte nicht gespeichert werden. Bitte erneut versuchen.");
                this.saveAdapterButton.Enabled = this.selectedAdapterAvailable;
                return;
            }

            this.SavedAdapterSettings = this.currentSettings.Clone();

            if (this.isInitialCalibrationRequired && !this.currentSettings.HasCalibrationData())
            {
                this.SelectedSettings = null;
                this.allowClose = false;
                this.statusLabel.Text = UiLanguage.Format(
                    "Calibration.AdapterSavedStatus",
                    "Internetverbindung gespeichert: {0}. Bitte Kalibration abschließen, mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen.",
                    this.currentSettings.GetAdapterDisplayName());
                this.startButton.Enabled = this.selectedAdapterAvailable;
                this.saveAdapterButton.Enabled = this.selectedAdapterAvailable;
                this.saveButton.Enabled = false;
                this.adapterComboBox.Enabled = true;
                this.AcceptButton = this.startButton;
                this.ActiveControl = this.startButton;
                return;
            }

            this.SelectedSettings = this.currentSettings.Clone();
            this.calibratedSettings = null;
            this.allowClose = false;
            this.statusLabel.Text = UiLanguage.Format(
                "Calibration.AdapterSavedStatus",
                "Internetverbindung gespeichert: {0}. Das Fenster bleibt für Kalibration, Speichern oder Abbrechen geöffnet.",
                this.currentSettings.GetAdapterDisplayName());
            this.startButton.Enabled = this.selectedAdapterAvailable && !this.calibrationTimer.Enabled;
            this.saveAdapterButton.Enabled = this.selectedAdapterAvailable && !this.calibrationTimer.Enabled;
            this.adapterComboBox.Enabled = !this.calibrationTimer.Enabled;
            this.AcceptButton = this.saveButton.Enabled ? this.saveButton : this.startButton;
            this.ActiveControl = this.saveButton.Enabled ? (Control)this.saveButton : this.startButton;
        }

        private void CancelButton_Click(object sender, EventArgs e)
        {
            this.SelectedSettings = null;
            this.calibratedSettings = null;
            this.allowClose = true;
            this.DialogResult = DialogResult.Cancel;
            this.Close();
        }

        private void SaveButton_Click(object sender, EventArgs e)
        {
            if (this.calibratedSettings != null)
            {
                this.SelectedSettings = this.calibratedSettings;
            }

            if (this.SelectedSettings == null)
            {
                return;
            }

            this.allowClose = true;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
        private void CalibrationTimer_Tick(object sender, EventArgs e)
        {
            if (this.activeSettings == null)
            {
                AppLog.WarnOnce(
                    "calibration-tick-without-active-settings",
                    "Calibration tick occurred without active settings. Calibration was stopped and reset to a ready state.");
                this.calibrationTimer.Stop();
                this.calibrationMeasuring = false;
                this.calibrationLastSampleUtc = DateTime.MinValue;
                this.progressBar.Value = 0;
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.ReadyStatus",
                    "Bereit für die Kalibration. Bitte mit Starten beginnen und später mit Speichern bestätigen oder mit Abbrechen schließen.");
                this.startButton.Enabled = true;
                this.SetCalibrationButtonText(this.startButton, UiLanguage.Get("Calibration.Start", "Starten"));
                this.saveButton.Enabled = false;
                this.saveAdapterButton.Enabled = true;
                this.adapterComboBox.Enabled = true;
                this.AcceptButton = this.startButton;
                this.ActiveControl = this.startButton;
                return;
            }

            if (this.classificationClient == null || !this.classificationClient.IsRunning)
            {
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.InternetUnavailable",
                    "Keine gültige Internetmessung - der Erfassungsprozess läuft nicht. Bitte Internetverkehr erzeugen und erneut starten.");
                this.progressBar.Value = 0;
                return;
            }

            TrafficClassificationSnapshot snapshot =
                Interlocked.Exchange(ref this.latestClassificationSnapshot, null);

            if (!this.calibrationMeasuring)
            {
                if (!this.TryBeginInternetMeasurement(snapshot))
                {
                    this.statusLabel.Text = UiLanguage.Get(
                        "Calibration.WaitingForInternet",
                        "Warte auf gültige Internetmessung ... 0 / 30 s");
                    this.progressBar.Value = 0;
                    return;
                }

                // Der Messzeitraum beginnt mit dem ersten gueltigen Internetwert.
                this.progressBar.Value = 0;
                this.statusLabel.Text = UiLanguage.Format(
                    "Calibration.RunningStatus",
                    "Kalibration laeuft... {0} / 30 s | DL {1} | UL {2}",
                    0,
                    TrafficRateFormatter.FormatSpeed(0D),
                    TrafficRateFormatter.FormatSpeed(0D));
                return;
            }

            if (snapshot == null)
            {
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.WaitingForInternet",
                    "Warte auf gültige Internetmessung ... 0 / 30 s");
                return;
            }

            if (!this.ProcessInternetSample(snapshot))
            {
                this.AbortCalibration(UiLanguage.Get(
                    "Calibration.MeasurementInterrupted",
                    "Messung unterbrochen (Erfassungsverlust oder Zaehlerwechsel). Es wurden keine neuen Kalibrationswerte gespeichert."));
                return;
            }

            this.elapsedSeconds++;
            this.progressBar.Value = Math.Min(CalibrationDurationSeconds, this.elapsedSeconds);
            this.statusLabel.Text = UiLanguage.Format(
                "Calibration.RunningStatus",
                "Kalibration laeuft... {0} / 30 s | DL {1} | UL {2}",
                this.elapsedSeconds,
                TrafficRateFormatter.FormatSpeed(this.currentDownloadBytesPerSecond),
                TrafficRateFormatter.FormatSpeed(this.currentUploadBytesPerSecond));

            if (this.elapsedSeconds >= CalibrationDurationSeconds)
            {
                this.FinishCalibration();
            }
        }

        // Liefert dem Dialog den jeweils letzten klassifizierten Internetwert.
        private void ClassificationSnapshotReceived(object sender, TrafficClassificationSnapshot snapshot)
        {
            if (snapshot != null)
            {
                Interlocked.Exchange(ref this.latestClassificationSnapshot, snapshot);
            }
        }

        private static bool IsInternetSnapshotUsable(TrafficClassificationSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return false;
            }

            return CalibrationInternetPolicy.IsUsable(
                snapshot.HasPhysicalAdapter,
                snapshot.ReceivedUtc,
                DateTime.UtcNow);
        }

        private bool TryBeginInternetMeasurement(TrafficClassificationSnapshot snapshot)
        {
            if (!IsInternetSnapshotUsable(snapshot))
            {
                return false;
            }

            this.calibrationMeasuring = true;
            this.calibrationEventsLostBaseline = snapshot.EventsLost;
            this.calibrationLastInternetDownload = snapshot.InternetDownloadBytes;
            this.calibrationLastInternetUpload = snapshot.InternetUploadBytes;
            this.calibrationLastSampleUtc = snapshot.ReceivedUtc;
            this.currentDownloadBytesPerSecond = 0D;
            this.currentUploadBytesPerSecond = 0D;
            this.downloadSamples.Clear();
            this.uploadSamples.Clear();
            this.totalSamples.Clear();
            this.elapsedSeconds = 0;
            this.peakBytesPerSecond = 0D;
            this.peakDownloadBytesPerSecond = 0D;
            this.peakUploadBytesPerSecond = 0D;
            AppLog.Info("Kalibration: Internetmessung gestartet.");
            return true;
        }

        // Verarbeitet einen Internetwert. false bedeutet: Messung ist nicht mehr verwertbar.
        private bool ProcessInternetSample(TrafficClassificationSnapshot snapshot)
        {
            if (!IsInternetSnapshotUsable(snapshot))
            {
                return false;
            }

            if (snapshot.EventsLost > this.calibrationEventsLostBaseline)
            {
                AppLog.WarnOnce(
                    "calibration-internet-events-lost",
                    "Kalibration: Erfassungsverluste erkannt; die Messung wird nicht als erfolgreich gewertet.");
                return false;
            }

            if (snapshot.InternetDownloadBytes < this.calibrationLastInternetDownload ||
                snapshot.InternetUploadBytes < this.calibrationLastInternetUpload)
            {
                AppLog.WarnOnce(
                    "calibration-internet-counter-reset",
                    "Kalibration: Internetzaehler sind zurueckgesprungen; die Messung wird nicht als erfolgreich gewertet.");
                return false;
            }

            long downloadDiff = snapshot.InternetDownloadBytes - this.calibrationLastInternetDownload;
            long uploadDiff = snapshot.InternetUploadBytes - this.calibrationLastInternetUpload;
            double elapsed = (snapshot.ReceivedUtc - this.calibrationLastSampleUtc).TotalSeconds;
            this.calibrationLastInternetDownload = snapshot.InternetDownloadBytes;
            this.calibrationLastInternetUpload = snapshot.InternetUploadBytes;
            this.calibrationLastSampleUtc = snapshot.ReceivedUtc;

            double downloadBytesPerSecond;
            double uploadBytesPerSecond;
            if (!CalibrationInternetPolicy.TryComputeRates(
                downloadDiff,
                uploadDiff,
                elapsed,
                out downloadBytesPerSecond,
                out uploadBytesPerSecond))
            {
                // Luecke in der Erfassung: naechster Wert bildet eine neue Basis.
                return true;
            }

            double totalBytesPerSecond = downloadBytesPerSecond + uploadBytesPerSecond;
            this.currentDownloadBytesPerSecond = downloadBytesPerSecond;
            this.currentUploadBytesPerSecond = uploadBytesPerSecond;
            this.downloadSamples.Add(downloadBytesPerSecond);
            this.uploadSamples.Add(uploadBytesPerSecond);
            this.totalSamples.Add(totalBytesPerSecond);
            if (downloadBytesPerSecond > this.peakDownloadBytesPerSecond)
            {
                this.peakDownloadBytesPerSecond = downloadBytesPerSecond;
            }
            if (uploadBytesPerSecond > this.peakUploadBytesPerSecond)
            {
                this.peakUploadBytesPerSecond = uploadBytesPerSecond;
            }
            if (totalBytesPerSecond > this.peakBytesPerSecond)
            {
                this.peakBytesPerSecond = totalBytesPerSecond;
            }
            return true;
        }

        // Die Internetzaehler fassen alle physischen Adapter zusammen. Bei manueller
        // Auswahl ist deshalb nur ein aktiver physischer Adapter eindeutig zuordenbar.
        private static int CountActivePhysicalAdapters()
        {
            try
            {
                int count = 0;
                foreach (NetworkInterface adapter in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (adapter != null && NetworkAdapterClassifier.IsCapturable(adapter))
                    {
                        count++;
                    }
                }
                return count;
            }
            catch (Exception)
            {
                return int.MaxValue;
            }
        }

        private void AbortCalibration(string grund)
        {
            this.calibrationTimer.Stop();
            this.calibrationMeasuring = false;
            this.calibratedSettings = null;
            this.progressBar.Value = 0;
            this.statusLabel.Text = grund;
            this.startButton.Enabled = true;
            this.SetCalibrationButtonText(this.startButton, UiLanguage.Get("Calibration.Remeasure", "Neu messen"));
            this.saveAdapterButton.Enabled = true;
            this.adapterComboBox.Enabled = true;
            this.saveButton.Enabled = false;
            this.rootLayout.PerformLayout();
            this.AcceptButton = this.startButton;
            this.ActiveControl = this.startButton;
        }
        // Gespeicherte Spitze: 95-%-Perzentil der Sekundenwerte statt Maximum,
        // damit ein einzelner Burst den Wert nicht nach oben verzerrt.
        private static double GetCalibrationPeak(List<double> samples, double fallback)
        {
            if (samples == null || samples.Count == 0)
            {
                return fallback;
            }

            return MathHelpers.RobustPeak(samples, CalibrationPeakPercentile);
        }

        private void FinishCalibration()
        {
            this.calibrationTimer.Stop();
            this.calibrationMeasuring = false;

            double measuredPeak = NormalizeCalibrationPeak(GetCalibrationPeak(this.totalSamples, this.peakBytesPerSecond));
            double measuredDownloadPeak = NormalizeCalibrationPeak(GetCalibrationPeak(this.downloadSamples, this.peakDownloadBytesPerSecond));
            double measuredUploadPeak = NormalizeCalibrationPeak(GetCalibrationPeak(this.uploadSamples, this.peakUploadBytesPerSecond));

            double storedPeak = IsUsefulCalibrationPeak(measuredPeak)
                ? measuredPeak
                : NormalizeCalibrationPeak(this.currentSettings.CalibrationPeakBytesPerSecond);

            double storedDownloadPeak = IsUsefulCalibrationPeak(measuredDownloadPeak)
                ? measuredDownloadPeak
                : NormalizeCalibrationPeak(this.currentSettings.CalibrationDownloadPeakBytesPerSecond);

            if (!IsUsefulCalibrationPeak(storedDownloadPeak))
            {
                storedDownloadPeak = IsUsefulCalibrationPeak(storedPeak) ? storedPeak : 0D;
            }

            double storedUploadPeak = IsUsefulCalibrationPeak(measuredUploadPeak)
                ? measuredUploadPeak
                : NormalizeCalibrationPeak(this.currentSettings.CalibrationUploadPeakBytesPerSecond);

            if (!IsUsefulCalibrationPeak(storedUploadPeak))
            {
                storedUploadPeak = IsUsefulCalibrationPeak(storedPeak) ? storedPeak : 0D;
            }

            if (!IsUsefulCalibrationPeak(storedPeak))
            {
                if (IsUsefulCalibrationPeak(storedDownloadPeak) || IsUsefulCalibrationPeak(storedUploadPeak))
                {
                    storedPeak = Math.Max(storedDownloadPeak, storedUploadPeak);
                }
                else
                {
                    storedPeak = 0D;
                }
            }

            if ((measuredPeak > 0D && !IsUsefulCalibrationPeak(measuredPeak)) ||
                (measuredDownloadPeak > 0D && !IsUsefulCalibrationPeak(measuredDownloadPeak)) ||
                (measuredUploadPeak > 0D && !IsUsefulCalibrationPeak(measuredUploadPeak)))
            {
                AppLog.WarnOnce(
                    "calibration-measured-peaks-too-small-" + GetCalibrationAdapterLogKey(this.activeSettings),
                    "Calibration measured traffic peaks were below the useful threshold and were not used as new calibration values.");
            }

            if (!IsUsefulCalibrationPeak(storedPeak) &&
                !IsUsefulCalibrationPeak(storedDownloadPeak) &&
                !IsUsefulCalibrationPeak(storedUploadPeak))
            {
                AppLog.WarnOnce(
                    "calibration-finished-without-traffic-" + GetCalibrationAdapterLogKey(this.activeSettings),
                    string.Format(
                        "Calibration finished without measurable traffic for '{0}'. Saving would keep zero-valued calibration data.",
                        this.activeSettings != null
                            ? this.activeSettings.GetAdapterDisplayName()
                            : this.currentSettings.GetAdapterDisplayName()));
            }

            bool hasUsefulCalibration = IsUsefulCalibrationPeak(storedPeak) ||
                IsUsefulCalibrationPeak(storedDownloadPeak) ||
                IsUsefulCalibrationPeak(storedUploadPeak);

            this.calibratedSettings = new MonitorSettings(
                this.activeSettings != null ? this.activeSettings.AdapterId : this.currentSettings.AdapterId,
                this.activeSettings != null ? this.activeSettings.AdapterName : this.currentSettings.AdapterName,
                storedPeak,
                storedDownloadPeak,
                storedUploadPeak,
                this.currentSettings.InitialCalibrationPromptHandled,
                this.currentSettings.InitialLanguagePromptHandled,
                this.currentSettings.TransparencyPercent,
                this.currentSettings.LanguageCode,
                this.currentSettings.HasSavedPopupLocation,
                this.currentSettings.PopupLocationX,
                this.currentSettings.PopupLocationY,
                this.currentSettings.PopupScalePercent,
                this.currentSettings.PanelSkinId,
                this.currentSettings.PopupDisplayMode,
                this.currentSettings.PopupSectionMode,
                this.currentSettings.RotatingMeterGlossEnabled,
                this.currentSettings.TaskbarIntegrationEnabled,
                this.currentSettings.ActivityBorderGlowEnabled,
                this.currentSettings.TaskbarPopupSectionMode);

            if (hasUsefulCalibration)
            {
                this.statusLabel.Text = UiLanguage.Format(
                    "Calibration.CompletedStatus",
                    "Kalibration abgeschlossen. DL {0} | UL {1}. Mit 'Speichern' bestätigen.",
                    TrafficRateFormatter.FormatSpeed(storedDownloadPeak),
                    TrafficRateFormatter.FormatSpeed(storedUploadPeak));
            }
            else
            {
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.CompletedWithoutUsefulTrafficStatus",
                    "Kalibration abgeschlossen, aber ohne ausreichend messbaren Datenverkehr. Bitte Speedtest starten und neu messen.");
            }

            this.startButton.Enabled = true;
            this.SetCalibrationButtonText(this.startButton, UiLanguage.Get("Calibration.Remeasure", "Neu messen"));
            this.saveAdapterButton.Enabled = true;
            this.adapterComboBox.Enabled = true;
            this.saveButton.Enabled = hasUsefulCalibration;
            this.rootLayout.PerformLayout();
            this.AcceptButton = hasUsefulCalibration ? this.saveButton : this.startButton;
            this.ActiveControl = hasUsefulCalibration ? (Control)this.saveButton : this.startButton;
        }

        private static double NormalizeCalibrationPeak(double value)
        {
            return MonitorSettings.NormalizeCalibrationBytesPerSecond(value);
        }

        private static bool IsUsefulCalibrationPeak(double value)
        {
            return NormalizeCalibrationPeak(value) >= MonitorSettings.MinimumUsefulCalibrationBytesPerSecond;
        }

        private static string GetCalibrationAdapterLogKey(MonitorSettings settings)
        {
            if (settings == null)
            {
                return "unknown";
            }

            if (!string.IsNullOrWhiteSpace(settings.AdapterId))
            {
                return settings.AdapterId;
            }

            if (!string.IsNullOrWhiteSpace(settings.AdapterName))
            {
                return settings.AdapterName;
            }

            return "automatic";
        }

        private void AdjustDialogLayout()
        {
            Rectangle workingArea = Screen.FromControl(this).WorkingArea;
            int layoutScreenMargin = Math.Max(80, this.Font.Height * 4);
            int widthReserve = this.calibrationDialogWidthReserve;
            int heightReserve = this.calibrationDialogHeightReserve;
            int minimumContentWidth = this.calibrationContentMinimumWidth;
            int wrapMinimumWidth = this.calibrationFooterWrapMinimumWidth;
            int speedtestMinimumContentWidth = this.calibrationFooterContentMinimumWidth;
            int minimumClientWidth = Math.Max(580, this.rootLayout.Padding.Horizontal + minimumContentWidth);
            int minimumClientHeight = Math.Max(92, this.rootLayout.Padding.Vertical + (this.Font.Height * 4));
            int maxClientWidth = Math.Max(520, workingArea.Width - layoutScreenMargin);
            int maxClientHeight = Math.Max(192, workingArea.Height - layoutScreenMargin);
            int targetWidth = Math.Min(Math.Max(minimumClientWidth, this.ClientSize.Width), maxClientWidth);
            string currentStatusText = this.statusLabel.Text;
            this.statusLabel.Text = this.GetCalibrationMeasurementStatusText();
            Size preferred = Size.Empty;
            int buttonPanelWidth = 0;

            for (int pass = 0; pass < 2; pass++)
            {
                int wrapWidth = Math.Max(wrapMinimumWidth, targetWidth - this.rootLayout.Padding.Horizontal);
                int speedtestContentWidth = wrapWidth;
                if (this.calibrationLogoControl != null)
                {
                    speedtestContentWidth = Math.Max(
                        speedtestMinimumContentWidth,
                        wrapWidth - this.calibrationLogoControl.Width - this.calibrationLogoControl.Margin.Horizontal);
                }
                this.infoLabel.MaximumSize = new Size(wrapWidth, 0);
                this.statusLabel.MaximumSize = new Size(wrapWidth, 0);
                this.speedtestHintLabel.MaximumSize = new Size(speedtestContentWidth, 0);
                this.speedtestLinksPanel.MaximumSize = new Size(speedtestContentWidth, int.MaxValue);
                this.speedtestNetLinkLabel.MaximumSize = new Size(speedtestContentWidth, 0);
                this.wieIstMeineIpLinkLabel.MaximumSize = new Size(speedtestContentWidth, 0);
                this.rootLayout.PerformLayout();

                preferred = this.rootLayout.GetPreferredSize(new Size(targetWidth, 0));
                buttonPanelWidth = this.calibrationButtonPanel.GetPreferredSize(Size.Empty).Width;
                int requiredWidth = Math.Min(
                    maxClientWidth,
                    Math.Max(
                        minimumClientWidth,
                        Math.Max(
                            preferred.Width + (widthReserve * 2),
                            buttonPanelWidth + this.rootLayout.Padding.Horizontal + widthReserve)));
                if (requiredWidth <= targetWidth)
                {
                    break;
                }

                targetWidth = requiredWidth;
            }

            int targetHeight = Math.Min(
                Math.Max(this.rootLayout.Padding.Vertical, preferred.Height + heightReserve),
                maxClientHeight);

            this.ClientSize = new Size(targetWidth, targetHeight);
            this.rootLayout.PerformLayout();
            int confirmedPreferredWidth = this.rootLayout.GetPreferredSize(new Size(0, this.ClientSize.Height)).Width;
            int confirmedPreferredHeight = this.rootLayout.GetPreferredSize(new Size(targetWidth, 0)).Height;
            int requiredClientWidthFromLayout = Math.Min(
                maxClientWidth,
                Math.Max(
                    minimumClientWidth,
                    Math.Max(
                        confirmedPreferredWidth + this.rootLayout.Padding.Horizontal + widthReserve,
                        buttonPanelWidth + this.rootLayout.Padding.Horizontal + widthReserve)));
            if (requiredClientWidthFromLayout > this.ClientSize.Width)
            {
                this.ClientSize = new Size(requiredClientWidthFromLayout, this.ClientSize.Height);
            }

            int confirmedClientWidth = this.ClientSize.Width;
            int requiredClientHeightFromLayout = Math.Min(
                maxClientHeight,
                Math.Max(
                    minimumClientHeight,
                    this.rootLayout.GetPreferredSize(new Size(confirmedClientWidth, 0)).Height + heightReserve));
            if (requiredClientHeightFromLayout > this.ClientSize.Height)
            {
                this.ClientSize = new Size(this.ClientSize.Width, requiredClientHeightFromLayout);
            }

            this.rootLayout.PerformLayout();
            int requiredClientWidthFromVisibleControls = Math.Max(
                minimumClientWidth,
                Math.Max(
                    this.calibrationButtonPanel.Right + this.calibrationButtonPanel.Margin.Right,
                    this.calibrationSpeedtestPanel.Right + this.calibrationSpeedtestPanel.Margin.Right) + this.rootLayout.Padding.Right);
            if (requiredClientWidthFromVisibleControls > this.ClientSize.Width)
            {
                this.ClientSize = new Size(requiredClientWidthFromVisibleControls, this.ClientSize.Height);
                this.rootLayout.PerformLayout();
            }

            int requiredClientHeightFromVisibleControls = Math.Max(
                minimumClientHeight,
                Math.Max(
                    this.calibrationButtonPanel.Bottom + this.calibrationButtonPanel.Margin.Bottom,
                    this.calibrationSpeedtestPanel.Bottom + this.calibrationSpeedtestPanel.Margin.Bottom) + this.rootLayout.Padding.Bottom);
            DialogLayoutHelper.EnsureMinimumClientHeight(this, requiredClientHeightFromVisibleControls);

            this.AutoScrollMinSize = Size.Empty;
            this.statusLabel.Text = currentStatusText;
            this.rootLayout.PerformLayout();
        }

        private string GetCalibrationMeasurementStatusText()
        {
            string adapterDisplayName = this.currentSettings != null
                ? this.currentSettings.GetAdapterDisplayName()
                : UiLanguage.Get("Monitoring.AdapterAutomatic", "Automatisch");

            string[] samples = new string[]
            {
                UiLanguage.Get(
                    "Calibration.ReadyStatus",
                    "Bereit für die Kalibration. Bitte mit 'Starten' beginnen und später mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen."),
                UiLanguage.Format(
                    "Calibration.AdapterSavedStatus",
                    "Internetverbindung gespeichert: {0}. Bitte Kalibration abschließen, mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen.",
                    adapterDisplayName),
                UiLanguage.Format(
                    "Calibration.RunningStatus",
                    "Kalibration läuft... {0} / 30 s | DL {1} | UL {2}",
                    CalibrationDurationSeconds,
                    "999,9 MB/s",
                    "999,9 MB/s"),
                UiLanguage.Format(
                    "Calibration.CompletedStatus",
                    "Kalibration abgeschlossen. DL {0} | UL {1}. Mit 'Speichern' bestätigen.",
                    "999,9 MB/s",
                    "999,9 MB/s"),
                UiLanguage.Get(
                    "Calibration.CompletedWithoutUsefulTrafficStatus",
                    "Kalibration abgeschlossen, aber ohne ausreichend messbaren Datenverkehr. Bitte Speedtest starten und neu messen."),
                UiLanguage.Get(
                    "Calibration.CloseHintDone",
                    "Kalibration abgeschlossen. Bitte mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen."),
                UiLanguage.Get(
                    "Calibration.CloseHintWaiting",
                    "Bitte 'Abbrechen' verwenden oder die Kalibration abschließen und mit 'Speichern' bestätigen."),
                UiLanguage.Format(
                    "Calibration.SaveAdapterFailed",
                    "Die Internetverbindung konnte nicht gespeichert werden. Bitte erneut versuchen.")
            };

            string longest = samples[0];
            for (int i = 1; i < samples.Length; i++)
            {
                if (samples[i].Length > longest.Length)
                {
                    longest = samples[i];
                }
            }

            return longest;
        }

        private MonitorSettings CreateSettingsFromSelectedAdapter(
            double calibrationPeakBytesPerSecond,
            double calibrationDownloadPeakBytesPerSecond,
            double calibrationUploadPeakBytesPerSecond)
        {
            AdapterListItem selectedItem = this.adapterComboBox.SelectedItem as AdapterListItem;
            if (selectedItem == null)
            {
                return this.currentSettings;
            }

            string adapterId = string.Empty;
            string adapterName = string.Empty;

            adapterId = selectedItem.Id;
            adapterName = selectedItem.Name;

            return new MonitorSettings(
                adapterId,
                adapterName,
                calibrationPeakBytesPerSecond,
                calibrationDownloadPeakBytesPerSecond,
                calibrationUploadPeakBytesPerSecond,
                this.currentSettings.InitialCalibrationPromptHandled,
                this.currentSettings.InitialLanguagePromptHandled,
                this.currentSettings.TransparencyPercent,
                this.currentSettings.LanguageCode,
                this.currentSettings.HasSavedPopupLocation,
                this.currentSettings.PopupLocationX,
                this.currentSettings.PopupLocationY,
                this.currentSettings.PopupScalePercent,
                this.currentSettings.PanelSkinId,
                this.currentSettings.PopupDisplayMode,
                this.currentSettings.PopupSectionMode,
                this.currentSettings.RotatingMeterGlossEnabled,
                this.currentSettings.TaskbarIntegrationEnabled,
                this.currentSettings.ActivityBorderGlowEnabled,
                this.currentSettings.TaskbarPopupSectionMode);
        }

        private void LoadAdapterItems()
        {
            List<AdapterListItem> items = NetworkSnapshot.GetAdapterItems();
            AdapterListItem automaticItem = new AdapterListItem(
                MonitorSettings.AutomaticAdapterId,
                string.Empty,
                UiLanguage.Get("Calibration.AdapterAutomatic", "Automatisch (bevorzugt LAN, sonst WLAN)"),
                true);
            this.adapterComboBox.Items.Add(automaticItem);

            int selectedIndex = this.currentSettings.UsesAutomaticAdapterSelection() ? 0 : -1;
            bool selectedAdapterFound = this.currentSettings.UsesAutomaticAdapterSelection();

            for (int i = 0; i < items.Count; i++)
            {
                AdapterListItem item = items[i];
                this.adapterComboBox.Items.Add(item);

                if (!string.IsNullOrEmpty(this.currentSettings.AdapterId) &&
                    string.Equals(item.Id, this.currentSettings.AdapterId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIndex = i + 1;
                    selectedAdapterFound = true;
                }
            }

            if (!selectedAdapterFound &&
                !string.IsNullOrEmpty(this.currentSettings.AdapterId))
            {
                AdapterListItem missingItem = new AdapterListItem(
                    this.currentSettings.AdapterId,
                    this.currentSettings.AdapterName,
                    UiLanguage.Format(
                        "Calibration.AdapterMissingItem",
                        "{0} (nicht verfügbar)",
                        this.currentSettings.GetAdapterDisplayName()),
                    false);
                this.adapterComboBox.Items.Add(missingItem);
                selectedIndex = this.adapterComboBox.Items.Count - 1;
            }
            else if (!selectedAdapterFound && this.adapterComboBox.Items.Count > 0 && selectedIndex < 0)
            {
                selectedIndex = 0;
            }

            if (selectedIndex >= 0 && selectedIndex < this.adapterComboBox.Items.Count)
            {
                this.adapterComboBox.SelectedIndex = selectedIndex;
            }
            else
            {
                this.adapterComboBox.SelectedIndex = -1;
            }
        }

        private void AdapterComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            this.UpdateAdapterAvailabilityUi();
        }

        private void UpdateAdapterAvailabilityUi()
        {
            AdapterListItem selectedItem = this.adapterComboBox.SelectedItem as AdapterListItem;
            this.selectedAdapterAvailable = selectedItem != null && selectedItem.IsAvailable;

            if (this.calibrationTimer.Enabled)
            {
                return;
            }

            this.startButton.Enabled = this.selectedAdapterAvailable;
            this.saveAdapterButton.Enabled = this.selectedAdapterAvailable;

            if (selectedItem == null)
            {
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.AdapterSelectionRequired",
                    "Bitte eine aktive Internetverbindung auswählen.");
                return;
            }

            if (!selectedItem.IsAvailable)
            {
                this.statusLabel.Text = UiLanguage.Format(
                    "Calibration.AdapterUnavailableStatus",
                    "Die gespeicherte Internetverbindung '{0}' ist derzeit nicht verfügbar. Bitte eine aktive Internetverbindung oder 'Automatisch' auswählen.",
                    this.currentSettings.GetAdapterDisplayName());
                return;
            }

            if (!this.saveButton.Enabled)
            {
                this.statusLabel.Text = UiLanguage.Get(
                    "Calibration.ReadyStatus",
                    "Bereit für die Kalibration. Bitte mit 'Starten' beginnen und später mit 'Speichern' bestätigen oder mit 'Abbrechen' schließen.");
            }
        }

    }

}

