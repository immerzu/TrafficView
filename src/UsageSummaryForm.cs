using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed class UsageWindowData
    {
        public UsageWindowData(
            string adapterDisplayName,
            TrafficUsageSummary dailySummary,
            TrafficUsageSummary monthlySummary,
            TrafficUsageSummary weeklySummary,
            bool isIncomplete = false,
            ClassifiedUsageSummaries classifiedSummaries = null,
            IList<UsageDaySample> days = null,
            DateTime? periodStartLocal = null,
            DateTime? periodEndLocal = null)
        {
            this.AdapterDisplayName = adapterDisplayName ?? string.Empty;
            this.DailySummary = dailySummary ?? new TrafficUsageSummary();
            this.MonthlySummary = monthlySummary ?? new TrafficUsageSummary();
            this.WeeklySummary = weeklySummary ?? new TrafficUsageSummary();
            this.IsIncomplete = isIncomplete;
            this.Classified = classifiedSummaries;
            this.Days = days;
            this.PeriodStartLocal = periodStartLocal ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1);
            this.PeriodEndLocal = periodEndLocal ?? this.PeriodStartLocal.AddMonths(1).AddDays(-1);
        }

        public string AdapterDisplayName { get; private set; }
        public TrafficUsageSummary DailySummary { get; private set; }
        public TrafficUsageSummary MonthlySummary { get; private set; }
        public TrafficUsageSummary WeeklySummary { get; private set; }
        public bool IsIncomplete { get; private set; }
        public ClassifiedUsageSummaries Classified { get; private set; }
        public IList<UsageDaySample> Days { get; private set; }
        public DateTime PeriodStartLocal { get; private set; }
        public DateTime PeriodEndLocal { get; private set; }
    }

    /// <summary>
    /// Fenster "Datenverbrauch": drei Reiter (Uebersicht, Tagesverlauf, Wochenverlauf),
    /// Abrechnung fuer den aktuellen Kalendermonat.
    /// </summary>
    internal sealed class UsageSummaryForm : Form
    {
        private static readonly Color IntranetAccent = Color.FromArgb(67, 160, 71);
        private static readonly Color InternetAccent = Color.FromArgb(30, 136, 229);
        private static readonly Color TotalAccent = Color.FromArgb(97, 97, 97);
        private static readonly Color IntranetRowTint = Color.FromArgb(235, 247, 236);
        private static readonly Color InternetRowTint = Color.FromArgb(233, 243, 253);
        private static readonly Color TotalRowTint = Color.FromArgb(242, 242, 242);
        private readonly Func<UsageWindowData> loadUsageWindowData;
        private readonly Func<bool> clearUsageData;
        private readonly Func<long, string> formatUsageAmount;
        private readonly Func<string, bool> exportUsageData;
        private readonly float uiScale = 1F;

        private readonly Label adapterValueLabel;
        private readonly Label periodLabel;
        private readonly Label dailyPeriodLabel;
        private readonly Label weeklyPeriodLabel;
        private readonly TabControl tabControl;
        private readonly TabPage overviewPage;
        private readonly TabPage dailyPage;
        private readonly TabPage weeklyPage;
        private readonly UsageSummaryCard intranetCard;
        private readonly UsageSummaryCard internetCard;
        private readonly UsageSummaryCard totalCard;
        private readonly TableLayoutPanel usageGrid;
        private readonly Label dailyHeaderLabel;
        private readonly Label weeklyHeaderLabel;
        private readonly Label monthlyHeaderLabel;
        private readonly Label dailyIntranetUploadValueLabel;
        private readonly Label weeklyIntranetUploadValueLabel;
        private readonly Label monthlyIntranetUploadValueLabel;
        private readonly Label dailyIntranetDownloadValueLabel;
        private readonly Label weeklyIntranetDownloadValueLabel;
        private readonly Label monthlyIntranetDownloadValueLabel;
        private readonly Label dailyIntranetTotalValueLabel;
        private readonly Label weeklyIntranetTotalValueLabel;
        private readonly Label monthlyIntranetTotalValueLabel;
        private readonly Label dailyInternetUploadValueLabel;
        private readonly Label weeklyInternetUploadValueLabel;
        private readonly Label monthlyInternetUploadValueLabel;
        private readonly Label dailyInternetDownloadValueLabel;
        private readonly Label weeklyInternetDownloadValueLabel;
        private readonly Label monthlyInternetDownloadValueLabel;
        private readonly Label dailyInternetTotalValueLabel;
        private readonly Label weeklyInternetTotalValueLabel;
        private readonly Label monthlyInternetTotalValueLabel;
        private readonly Label dailyTotalUploadValueLabel;
        private readonly Label weeklyTotalUploadValueLabel;
        private readonly Label monthlyTotalUploadValueLabel;
        private readonly Label dailyTotalDownloadValueLabel;
        private readonly Label weeklyTotalDownloadValueLabel;
        private readonly Label monthlyTotalDownloadValueLabel;
        private readonly Label dailyTotalValueLabel;
        private readonly Label weeklyTotalValueLabel;
        private readonly Label monthlyTotalValueLabel;
        private readonly UsageBarChart dailyChart;
        private readonly UsageBarChart weeklyChart;
        private readonly ComboBox dailyModeCombo;
        private readonly ComboBox weeklyModeCombo;
        private UsageActionButton exportButton;
        private UsageActionButton clearButton;
        private UsageActionButton okButton;
        private readonly Timer refreshTimer;
        private readonly Font boldFont;
        private int loadedMonthKey;
        private string adapterDisplayNameForExport;

        public UsageSummaryForm(
            Func<UsageWindowData> loadUsageWindowData,
            Func<bool> clearUsageData,
            Func<long, string> formatUsageAmount,
            Func<string, bool> exportUsageData)
        {
            this.loadUsageWindowData = loadUsageWindowData;
            this.clearUsageData = clearUsageData;
            this.formatUsageAmount = formatUsageAmount;
            this.exportUsageData = exportUsageData;

            this.Text = UiLanguage.Get("UsageWindow.Title", "Datenverbrauch");
            this.AccessibleName = this.Text;
            this.AccessibleRole = AccessibleRole.Dialog;
            this.TopMost = false;
            float scaleOverride;
            if (float.TryParse(Environment.GetEnvironmentVariable("TRAFFICVIEW_UI_SCALE"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scaleOverride) &&
                scaleOverride >= 1F && scaleOverride <= 4F)
            {
                this.uiScale = scaleOverride;
            }

            this.AutoScaleMode = this.uiScale > 1.01F ? AutoScaleMode.None : AutoScaleMode.Font;
            this.AutoScaleDimensions = new SizeF(7F, 15F);
            this.Font = new Font("Segoe UI", 9F * this.uiScale, FontStyle.Regular, GraphicsUnit.Point);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.ShowInTaskbar = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.ClientSize = new Size((int)Math.Round(800F * this.uiScale), (int)Math.Round(680F * this.uiScale));
            this.BackColor = Color.FromArgb(250, 251, 253);
            this.boldFont = new Font(this.Font, FontStyle.Bold);

            this.Padding = new Padding(S(12), S(10), S(12), S(10));

            this.adapterValueLabel = new Label();
            this.adapterValueLabel.AutoSize = true;
            this.adapterValueLabel.Font = this.boldFont;
            this.adapterValueLabel.Margin = new Padding(0, 0, S(8), S(4));

            Panel header = new Panel();
            header.Dock = DockStyle.Top;
            header.Height = this.Font.Height + S(10);
            header.Margin = new Padding(0);
            this.tabControl = new UsageTabControl();
            ((UsageTabControl)this.tabControl).UiScale = this.uiScale;
            this.tabControl.Dock = DockStyle.Fill;
            this.tabControl.Margin = new Padding(0, 4, 0, 8);

            this.overviewPage = CreatePage("UsageWindow.TabOverview", "Uebersicht");
            this.dailyPage = CreatePage("UsageWindow.TabDaily", "Tagesverlauf");
            this.weeklyPage = CreatePage("UsageWindow.TabWeekly", "Wochenverlauf");
            this.tabControl.TabPages.Add(this.overviewPage);
            this.tabControl.TabPages.Add(this.dailyPage);
            this.tabControl.TabPages.Add(this.weeklyPage);
            ((UsageTabControl)this.tabControl).RecalculateItemSize();

            this.periodLabel = CreatePeriodLabel();
            this.dailyPeriodLabel = CreatePeriodLabel();
            this.weeklyPeriodLabel = CreatePeriodLabel();


            this.intranetCard = new UsageSummaryCard();
            this.intranetCard.Title = UiLanguage.Get("UsageWindow.SummaryIntranet", "Intranet");
            this.intranetCard.AccentColor = IntranetAccent;
            this.internetCard = new UsageSummaryCard();
            this.internetCard.Title = UiLanguage.Get("UsageWindow.SummaryInternet", "Internet");
            this.internetCard.AccentColor = InternetAccent;
            this.totalCard = new UsageSummaryCard();
            this.totalCard.Title = UiLanguage.Get("UsageWindow.SummaryTotal", "Gesamt");
            this.totalCard.AccentColor = TotalAccent;

            TableLayoutPanel cards = new TableLayoutPanel();
            cards.Dock = DockStyle.Top;
            cards.Height = Math.Max(80, (GetLineHeight() * 3) + 16);
            cards.ColumnCount = 3;
            cards.RowCount = 1;
            cards.Margin = new Padding(0, 0, 0, S(8));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.33F));
            cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.34F));
            cards.Controls.Add(this.intranetCard, 0, 0);
            cards.Controls.Add(this.internetCard, 1, 0);
            cards.Controls.Add(this.totalCard, 2, 0);
            this.intranetCard.Dock = DockStyle.Fill;
            this.internetCard.Dock = DockStyle.Fill;
            this.totalCard.Dock = DockStyle.Fill;
            this.intranetCard.Margin = new Padding(0, 0, S(6), 0);
            this.internetCard.Margin = new Padding(S(6), 0, S(6), 0);
            this.totalCard.Margin = new Padding(S(6), 0, 0, 0);

            this.usageGrid = new TableLayoutPanel();
            this.usageGrid.Dock = DockStyle.Fill;
            this.usageGrid.AutoSize = false;
            this.usageGrid.ColumnCount = 4;
            this.usageGrid.RowCount = 13;
            this.usageGrid.Margin = new Padding(0);
            this.usageGrid.Padding = new Padding(0);
            this.usageGrid.BackColor = Color.White;
            this.usageGrid.CellBorderStyle = TableLayoutPanelCellBorderStyle.Single;
            this.usageGrid.SizeChanged += delegate { this.ApplyTableRegion(); };
            this.usageGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 34F));
            this.usageGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
            this.usageGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
            this.usageGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 22F));
            this.usageGrid.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));

            Font headerFont = this.boldFont;
            this.dailyHeaderLabel = CreateCellLabel(UiLanguage.Get("UsageWindow.ColumnToday", "Heute"), headerFont, ContentAlignment.MiddleRight);
            this.weeklyHeaderLabel = CreateCellLabel(UiLanguage.Get("UsageWindow.ColumnWeek", "Woche"), headerFont, ContentAlignment.MiddleRight);
            this.monthlyHeaderLabel = CreateCellLabel(UiLanguage.Get("UsageWindow.ColumnMonth", "Monat"), headerFont, ContentAlignment.MiddleRight);
            this.usageGrid.Controls.Add(CreateCellLabel(UiLanguage.Get("UsageWindow.ColumnTrafficType", "Verkehrsart"), headerFont, ContentAlignment.MiddleLeft), 0, 0);
            this.usageGrid.Controls.Add(this.dailyHeaderLabel, 1, 0);
            this.usageGrid.Controls.Add(this.weeklyHeaderLabel, 2, 0);
            this.usageGrid.Controls.Add(this.monthlyHeaderLabel, 3, 0);

            AddGroupRow(this.usageGrid, 1, UiLanguage.Get("UsageWindow.SummaryIntranet", "Intranet"), IntranetRowTint, IntranetAccent);
            this.dailyIntranetUploadValueLabel = AddDataRow(this.usageGrid, 2, UiLanguage.Get("UsageWindow.RowUpload", "Upload"), false);
            this.weeklyIntranetUploadValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 2);
            this.monthlyIntranetUploadValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 2);
            this.dailyIntranetDownloadValueLabel = AddDataRow(this.usageGrid, 3, UiLanguage.Get("UsageWindow.RowDownload", "Download"), false);
            this.weeklyIntranetDownloadValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 3);
            this.monthlyIntranetDownloadValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 3);
            this.dailyIntranetTotalValueLabel = AddDataRow(this.usageGrid, 4, UiLanguage.Get("UsageWindow.RowSum", "Summe"), true);
            this.weeklyIntranetTotalValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 4);
            this.monthlyIntranetTotalValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 4);

            AddGroupRow(this.usageGrid, 5, UiLanguage.Get("UsageWindow.SummaryInternet", "Internet"), InternetRowTint, InternetAccent);
            this.dailyInternetUploadValueLabel = AddDataRow(this.usageGrid, 6, UiLanguage.Get("UsageWindow.RowUpload", "Upload"), false);
            this.weeklyInternetUploadValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 6);
            this.monthlyInternetUploadValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 6);
            this.dailyInternetDownloadValueLabel = AddDataRow(this.usageGrid, 7, UiLanguage.Get("UsageWindow.RowDownload", "Download"), false);
            this.weeklyInternetDownloadValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 7);
            this.monthlyInternetDownloadValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 7);
            this.dailyInternetTotalValueLabel = AddDataRow(this.usageGrid, 8, UiLanguage.Get("UsageWindow.RowSum", "Summe"), true);
            this.weeklyInternetTotalValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 8);
            this.monthlyInternetTotalValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 8);

            AddGroupRow(this.usageGrid, 9, UiLanguage.Get("UsageWindow.SummaryTotal", "Gesamt"), TotalRowTint, TotalAccent);
            this.dailyTotalUploadValueLabel = AddDataRow(this.usageGrid, 10, UiLanguage.Get("UsageWindow.RowUpload", "Upload"), false);
            this.weeklyTotalUploadValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 10);
            this.monthlyTotalUploadValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 10);
            this.dailyTotalDownloadValueLabel = AddDataRow(this.usageGrid, 11, UiLanguage.Get("UsageWindow.RowDownload", "Download"), false);
            this.weeklyTotalDownloadValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 11);
            this.monthlyTotalDownloadValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 11);
            this.dailyTotalValueLabel = AddDataRow(this.usageGrid, 12, UiLanguage.Get("UsageWindow.RowSum", "Summe"), true);
            this.weeklyTotalValueLabel = (Label)this.usageGrid.GetControlFromPosition(2, 12);
            this.monthlyTotalValueLabel = (Label)this.usageGrid.GetControlFromPosition(3, 12);

            TableLayoutPanel overviewLayout = new TableLayoutPanel();
            overviewLayout.Dock = DockStyle.Fill;
            overviewLayout.ColumnCount = 1;
            overviewLayout.RowCount = 2;
            overviewLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            overviewLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            overviewLayout.Controls.Add(cards, 0, 0);
            overviewLayout.Controls.Add(this.usageGrid, 0, 1);
            AttachPageContent(this.overviewPage, overviewLayout, this.periodLabel);

            this.dailyChart = CreateChart();
            this.weeklyChart = CreateChart();
            this.dailyModeCombo = CreateModeCombo(delegate { this.dailyChart.Mode = GetMode(this.dailyModeCombo); });
            this.weeklyModeCombo = CreateModeCombo(delegate { this.weeklyChart.Mode = GetMode(this.weeklyModeCombo); });
            AttachPageContent(this.dailyPage, CreateChartPage(this.dailyModeCombo, this.dailyChart), this.dailyPeriodLabel);
            AttachPageContent(this.weeklyPage, CreateChartPage(this.weeklyModeCombo, this.weeklyChart), this.weeklyPeriodLabel);

            FlowLayoutPanel buttons = CreateActionBar();
            header.Controls.Add(this.adapterValueLabel);
            this.adapterValueLabel.Location = new Point(0, S(2));

            Panel tabHost = new Panel();
            tabHost.Dock = DockStyle.Fill;
            tabHost.Margin = new Padding(0);
            tabHost.Padding = new Padding(0, S(4), 0, S(8));
            tabHost.BackColor = Color.White;
            tabHost.Controls.Add(this.tabControl);

            this.Controls.Add(tabHost);
            this.Controls.Add(buttons);
            this.Controls.Add(header);

            this.tabControl.SelectedIndex = 0;
            this.LoadData();
            this.tabControl.SelectedIndexChanged += delegate { this.tabControl.Focus(); };

            this.refreshTimer = new Timer();
            this.refreshTimer.Interval = 30000;
            this.refreshTimer.Tick += this.RefreshTimer_Tick;
            this.refreshTimer.Start();
        }

        private void AttachPageContent(TabPage page, Control content, Label periodLabel)
        {
            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.ColumnCount = 1;
            layout.RowCount = 2;
            layout.Margin = new Padding(0);
            layout.Padding = new Padding(0);
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            periodLabel.AutoSize = true;
            periodLabel.Dock = DockStyle.Top;
            periodLabel.Padding = new Padding(S(10), S(4), S(10), S(2));

            Panel contentHost = new Panel();
            contentHost.Dock = DockStyle.Fill;
            contentHost.Margin = new Padding(0);
            contentHost.Padding = new Padding(S(10), S(4), S(10), S(8));
            contentHost.BackColor = Color.White;
            content.Dock = DockStyle.Fill;
            contentHost.Controls.Add(content);

            layout.Controls.Add(periodLabel, 0, 0);
            layout.Controls.Add(contentHost, 0, 1);
            page.Controls.Add(layout);
        }
        private Label CreatePeriodLabel()
        {
            Label label = new Label();
            label.Dock = DockStyle.Fill;
            label.AutoSize = false;
            label.ForeColor = Color.FromArgb(90, 90, 90);
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Padding = new Padding(0, 0, 0, 2);
            return label;
        }

        private static TabPage CreatePage(string key, string fallback)
        {
            TabPage page = new TabPage(UiLanguage.Get(key, fallback));
            page.BackColor = Color.White;
            page.Padding = new Padding(8, 8, 8, 8);
            return page;
        }

        private static Label CreateCellLabel(string text, Font font, ContentAlignment alignment)
        {
            Label label = new Label();
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0);
            label.AutoSize = false;
            label.TextAlign = alignment;
            label.Font = font;
            label.Padding = new Padding(6, 0, 6, 0);
            return label;
        }

        private void AddGroupRow(TableLayoutPanel grid, int row, string text, Color background, Color foreground)
        {
            Label label = new Label();
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.Margin = new Padding(0);
            label.AutoSize = false;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Font = this.boldFont;
            label.BackColor = background;
            label.ForeColor = foreground;
            label.Padding = new Padding(6, 0, 6, 0);
            grid.Controls.Add(label, 0, row);
            grid.SetColumnSpan(label, 4);
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        }

        private Label AddDataRow(TableLayoutPanel grid, int row, string text, bool emphasized)
        {
            Label caption = CreateCellLabel(text, this.Font, ContentAlignment.MiddleLeft);
            if (emphasized)
            {
                caption.Font = this.boldFont;
            }

            grid.Controls.Add(caption, 0, row);
            Label daily = CreateCellLabel(string.Empty, emphasized ? this.boldFont : this.Font, ContentAlignment.MiddleRight);
            Label weekly = CreateCellLabel(string.Empty, emphasized ? this.boldFont : this.Font, ContentAlignment.MiddleRight);
            Label monthly = CreateCellLabel(string.Empty, emphasized ? this.boldFont : this.Font, ContentAlignment.MiddleRight);
            if (emphasized)
            {
                caption.BackColor = Color.FromArgb(247, 249, 252);
                daily.BackColor = Color.FromArgb(247, 249, 252);
                weekly.BackColor = Color.FromArgb(247, 249, 252);
                monthly.BackColor = Color.FromArgb(247, 249, 252);
            }

            grid.Controls.Add(daily, 1, row);
            grid.Controls.Add(weekly, 2, row);
            grid.Controls.Add(monthly, 3, row);
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            return daily;
        }

        private UsageBarChart CreateChart()
        {
            UsageBarChart chart = new UsageBarChart();
            chart.Dock = DockStyle.Fill;
            chart.Margin = new Padding(0, 4, 0, 0);
            chart.LegendIntranet = UiLanguage.Get("UsageWindow.SummaryIntranet", "Intranet");
            chart.LegendInternet = UiLanguage.Get("UsageWindow.SummaryInternet", "Internet");
            chart.NoDataText = UiLanguage.Get("UsageWindow.NoData", "keine Daten");
            chart.FutureText = UiLanguage.Get("UsageWindow.Future", "zukuenftig");
            chart.NoClassifiedHint = UiLanguage.Get("UsageWindow.NoClassifiedData", "Keine klassifizierten Daten");
            chart.NoClassifiedDetail = UiLanguage.Get("UsageWindow.NoClassifiedDetail", "Aktivieren Sie die klassifizierte Messung im Menue.");
            chart.IntranetLabel = UiLanguage.Get("UsageWindow.SummaryIntranet", "Intranet");
            chart.InternetLabel = UiLanguage.Get("UsageWindow.SummaryInternet", "Internet");
            chart.TotalLabel = UiLanguage.Get("UsageWindow.SummaryTotal", "Gesamt");
            return chart;
        }

        private static ComboBox CreateModeCombo(EventHandler changed)
        {
            ComboBox combo = new ComboBox();
            combo.DropDownStyle = ComboBoxStyle.DropDownList;
            combo.Width = 140;
            combo.Items.Add(UiLanguage.Get("UsageWindow.ModeTotal", "Gesamt"));
            combo.Items.Add(UiLanguage.Get("UsageWindow.ModeDownload", "Download"));
            combo.Items.Add(UiLanguage.Get("UsageWindow.ModeUpload", "Upload"));
            combo.SelectedIndex = 0;
            combo.SelectedIndexChanged += changed;
            return combo;
        }

        private static UsageSeriesMode GetMode(ComboBox combo)
        {
            switch (combo.SelectedIndex)
            {
                case 1:
                    return UsageSeriesMode.Download;
                case 2:
                    return UsageSeriesMode.Upload;
                default:
                    return UsageSeriesMode.Total;
            }
        }

        private Panel CreateChartPage(ComboBox modeCombo, UsageBarChart chart)
        {
            Panel page = new Panel();
            page.Dock = DockStyle.Fill;
            page.BackColor = Color.White;

            FlowLayoutPanel toolbar = new FlowLayoutPanel();
            toolbar.Dock = DockStyle.Top;
            toolbar.AutoSize = true;
            toolbar.WrapContents = false;
            toolbar.Margin = new Padding(0);
            Label caption = new Label();
            caption.Text = UiLanguage.Get("UsageWindow.Show", "Anzeigen:");
            caption.AutoSize = true;
            caption.Margin = new Padding(0, 6, 6, 0);
            toolbar.Controls.Add(caption);
            toolbar.Controls.Add(modeCombo);

            page.Controls.Add(chart);
            page.Controls.Add(toolbar);
            return page;
        }

        private FlowLayoutPanel CreateActionBar()
        {
            FlowLayoutPanel panel = new FlowLayoutPanel();
            panel.Dock = DockStyle.Bottom;
            panel.FlowDirection = FlowDirection.RightToLeft;
            panel.WrapContents = false;
            panel.AutoSize = false;
            panel.BackColor = Color.FromArgb(250, 251, 253);
            panel.Margin = new Padding(0);
            panel.Padding = new Padding(0, S(4), 0, 0);
            panel.Height = S(30) + S(4);

            this.okButton = CreateActionButton("UsageWindow.Ok", "OK", 90);
            this.okButton.Click += delegate { this.Close(); };
            this.clearButton = CreateActionButton("UsageWindow.Clear", "Verbrauchsdaten loeschen", 200);
            this.clearButton.Click += this.ClearButton_Click;
            this.exportButton = CreateActionButton("UsageWindow.ExportCsv", "CSV exportieren...", 160);
            this.exportButton.Click += this.ExportButton_Click;

            panel.Controls.Add(this.okButton);
            panel.Controls.Add(this.clearButton);
            panel.Controls.Add(this.exportButton);

            this.AcceptButton = this.okButton;
            this.CancelButton = this.okButton;
            return panel;
        }

        private UsageActionButton CreateActionButton(string key, string fallback, int minimumWidth)
        {
            UsageActionButton button = new UsageActionButton();
            button.Text = UiLanguage.Get(key, fallback);
            int textWidth = TextRenderer.MeasureText(
                button.Text,
                this.Font,
                Size.Empty,
                TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding).Width;
            button.Size = new Size(Math.Max(S(minimumWidth), textWidth + S(34)), S(30));
            button.Margin = new Padding(6, 0, 0, 0);
            button.AccessibleName = button.Text;
            return button;
        }
        private void LoadData()
        {
            UsageWindowData data = this.loadUsageWindowData != null ? this.loadUsageWindowData() : null;
            if (data == null)
            {
                data = new UsageWindowData(string.Empty, new TrafficUsageSummary(), new TrafficUsageSummary(), new TrafficUsageSummary());
            }

            this.ApplyUsageData(data);
            this.loadedMonthKey = data.PeriodStartLocal.Year * 12 + data.PeriodStartLocal.Month;
        }


        private void ApplyTableRegion()
        {
            if (this.usageGrid.Width <= 0 || this.usageGrid.Height <= 0)
            {
                return;
            }

            int radius = Math.Max(4, (int)Math.Round(6F * (this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F)));
            using (GraphicsPath path = RoundedPathFactory.Create(
                new Rectangle(0, 0, this.usageGrid.Width, this.usageGrid.Height),
                radius))
            {
                Region oldRegion = this.usageGrid.Region;
                this.usageGrid.Region = new Region(path);
                if (oldRegion != null)
                {
                    oldRegion.Dispose();
                }
            }
        }
        private void ApplyUsageData(UsageWindowData usageWindowData)
        {
            string adapterText = usageWindowData.AdapterDisplayName ?? string.Empty;
            this.adapterDisplayNameForExport = adapterText;
            if (usageWindowData.IsIncomplete)
            {
                adapterText = adapterText + " (" + UiLanguage.Get("UsageWindow.IncompleteSums", "Summen unvollstaendig") + ")";
            }

            this.adapterValueLabel.Text = adapterText;
            string periodText = UiLanguage.Format(
                "UsageWindow.PeriodFormat",
                "Abrechnungszeitraum: {0} - {1}",
                usageWindowData.PeriodStartLocal.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture),
                usageWindowData.PeriodEndLocal.ToString("dd.MM.yyyy", CultureInfo.CurrentCulture));
            this.periodLabel.Text = periodText;
            this.dailyPeriodLabel.Text = periodText;
            this.weeklyPeriodLabel.Text = periodText;

            this.SetTotalRows(usageWindowData);
            this.SetClassifiedRows(usageWindowData);

            ClassifiedUsageSummaries classified = usageWindowData.Classified;
            bool hasClassified = classified != null && classified.HasData;
            this.intranetCard.Value = hasClassified
                ? this.formatUsageAmount(classified.Monthly.IntranetDownloadBytes + classified.Monthly.IntranetUploadBytes)
                : MissingValue;
            this.internetCard.Value = hasClassified
                ? this.formatUsageAmount(classified.Monthly.InternetDownloadBytes + classified.Monthly.InternetUploadBytes)
                : MissingValue;
            this.totalCard.Value = this.formatUsageAmount(usageWindowData.MonthlySummary.TotalBytes);

            this.UpdateCharts(usageWindowData);
            this.LayoutTable(usageWindowData);
        }

        private void SetTotalRows(UsageWindowData data)
        {
            this.dailyTotalUploadValueLabel.Text = this.formatUsageAmount(data.DailySummary.UploadBytes);
            this.weeklyTotalUploadValueLabel.Text = this.formatUsageAmount(data.WeeklySummary.UploadBytes);
            this.monthlyTotalUploadValueLabel.Text = this.formatUsageAmount(data.MonthlySummary.UploadBytes);
            this.dailyTotalDownloadValueLabel.Text = this.formatUsageAmount(data.DailySummary.DownloadBytes);
            this.weeklyTotalDownloadValueLabel.Text = this.formatUsageAmount(data.WeeklySummary.DownloadBytes);
            this.monthlyTotalDownloadValueLabel.Text = this.formatUsageAmount(data.MonthlySummary.DownloadBytes);
            this.dailyTotalValueLabel.Text = this.formatUsageAmount(data.DailySummary.TotalBytes);
            this.weeklyTotalValueLabel.Text = this.formatUsageAmount(data.WeeklySummary.TotalBytes);
            this.monthlyTotalValueLabel.Text = this.formatUsageAmount(data.MonthlySummary.TotalBytes);
        }

        private void SetClassifiedRows(UsageWindowData data)
        {
            ClassifiedUsageSummaries classified = data.Classified;
            bool hasClassified = classified != null && classified.HasData;
            string missing = MissingValue;
            this.dailyIntranetUploadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Daily.IntranetUploadBytes) : missing;
            this.weeklyIntranetUploadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Weekly.IntranetUploadBytes) : missing;
            this.monthlyIntranetUploadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Monthly.IntranetUploadBytes) : missing;
            this.dailyIntranetDownloadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Daily.IntranetDownloadBytes) : missing;
            this.weeklyIntranetDownloadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Weekly.IntranetDownloadBytes) : missing;
            this.monthlyIntranetDownloadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Monthly.IntranetDownloadBytes) : missing;
            this.dailyIntranetTotalValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Daily.IntranetDownloadBytes + classified.Daily.IntranetUploadBytes) : missing;
            this.weeklyIntranetTotalValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Weekly.IntranetDownloadBytes + classified.Weekly.IntranetUploadBytes) : missing;
            this.monthlyIntranetTotalValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Monthly.IntranetDownloadBytes + classified.Monthly.IntranetUploadBytes) : missing;
            this.dailyInternetUploadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Daily.InternetUploadBytes) : missing;
            this.weeklyInternetUploadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Weekly.InternetUploadBytes) : missing;
            this.monthlyInternetUploadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Monthly.InternetUploadBytes) : missing;
            this.dailyInternetDownloadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Daily.InternetDownloadBytes) : missing;
            this.weeklyInternetDownloadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Weekly.InternetDownloadBytes) : missing;
            this.monthlyInternetDownloadValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Monthly.InternetDownloadBytes) : missing;
            this.dailyInternetTotalValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Daily.InternetDownloadBytes + classified.Daily.InternetUploadBytes) : missing;
            this.weeklyInternetTotalValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Weekly.InternetDownloadBytes + classified.Weekly.InternetUploadBytes) : missing;
            this.monthlyInternetTotalValueLabel.Text = hasClassified ? this.formatUsageAmount(classified.Monthly.InternetDownloadBytes + classified.Monthly.InternetUploadBytes) : missing;
        }

        private void UpdateCharts(UsageWindowData data)
        {
            List<UsageBarGroup> dayGroups = new List<UsageBarGroup>();
            List<UsageBarGroup> weekGroups = new List<UsageBarGroup>();

            DateTime monthStart = data.PeriodStartLocal;
            DateTime monthEnd = data.PeriodEndLocal;
            DateTime today = DateTime.Now.Date;

            for (int day = 1; day <= monthEnd.Day; day++)
            {
                DateTime date = new DateTime(monthStart.Year, monthStart.Month, day);
                UsageDaySample sample = FindDay(data.Days, date);
                UsageBarGroup group = new UsageBarGroup();
                group.Label = day.ToString(CultureInfo.CurrentCulture);
                group.StartDate = date;
                group.EndDate = date;
                group.IsFuture = date > today;
                group.HasClassifiedData = sample != null && sample.HasClassifiedData;
                if (sample != null)
                {
                    group.IntranetDownloadBytes = sample.IntranetDownloadBytes;
                    group.IntranetUploadBytes = sample.IntranetUploadBytes;
                    group.InternetDownloadBytes = sample.InternetDownloadBytes;
                    group.InternetUploadBytes = sample.InternetUploadBytes;
                }

                dayGroups.Add(group);
            }

            foreach (UsageDateRange range in UsagePeriodMath.GetWeekRanges(monthStart, monthEnd))
            {
                DateTime rangeStart = range.Start;
                DateTime rangeEnd = range.End;

                UsageBarGroup weekGroup = new UsageBarGroup();
                weekGroup.StartDate = rangeStart;
                weekGroup.EndDate = rangeEnd;
                weekGroup.IsFuture = rangeStart > today;
                weekGroup.Label = rangeStart.ToString("dd.MM.", CultureInfo.CurrentCulture);
                weekGroup.SubLabel = rangeEnd.ToString("dd.MM.", CultureInfo.CurrentCulture);

                DateTime cursor = rangeStart;
                while (cursor <= rangeEnd)
                {
                    UsageDaySample sample = FindDay(data.Days, cursor);
                    if (sample != null && sample.HasClassifiedData)
                    {
                        weekGroup.HasClassifiedData = true;
                        weekGroup.IntranetDownloadBytes += sample.IntranetDownloadBytes;
                        weekGroup.IntranetUploadBytes += sample.IntranetUploadBytes;
                        weekGroup.InternetDownloadBytes += sample.InternetDownloadBytes;
                        weekGroup.InternetUploadBytes += sample.InternetUploadBytes;
                    }

                    cursor = cursor.AddDays(1);
                }

                weekGroups.Add(weekGroup);
            }
            this.dailyChart.LegendIntranet = this.intranetCard.Title;
            this.dailyChart.LegendInternet = this.internetCard.Title;
            this.dailyChart.SetGroups(dayGroups);
            this.dailyChart.Mode = GetMode(this.dailyModeCombo);
            this.weeklyChart.SetGroups(weekGroups);
            this.weeklyChart.Mode = GetMode(this.weeklyModeCombo);
        }

        private static UsageDaySample FindDay(IList<UsageDaySample> days, DateTime date)
        {
            if (days == null)
            {
                return null;
            }

            for (int i = 0; i < days.Count; i++)
            {
                if (days[i].Date.Date == date.Date)
                {
                    return days[i];
                }
            }

            return null;
        }

        private int S(int value)
        {
            return (int)Math.Round(value * this.uiScale);
        }
        private int GetLineHeight()
        {
            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int measured = TextRenderer.MeasureText("Ag", this.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Height;
            int cap = Math.Max(14, (int)Math.Round(22F * scale * this.uiScale));
            return Math.Max(12, Math.Min(measured, cap));
        }
        private void LayoutTable(UsageWindowData data)
        {
            float scale = this.DeviceDpi > 0 ? this.DeviceDpi / 96F : 1F;
            int lineHeight = GetLineHeight();
            int headerHeight = lineHeight + 7;
            int groupHeight = lineHeight + 5;
            int dataHeight = lineHeight + 3;
            this.usageGrid.RowStyles[0].Height = headerHeight;
            for (int row = 1; row < 13; row++)
            {
                while (this.usageGrid.RowStyles.Count <= row)
                {
                    this.usageGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F / 9F));
                }

                bool groupRow = row == 1 || row == 5 || row == 9;
                this.usageGrid.RowStyles[row].SizeType = groupRow ? SizeType.Absolute : SizeType.Percent;
                this.usageGrid.RowStyles[row].Height = groupRow ? groupHeight : (100F / 9F);
            }

            int minimumHeight = headerHeight + (groupHeight * 3) + (dataHeight * 9) + 14;
            this.usageGrid.MinimumSize = new Size(0, minimumHeight);
            this.ApplyTableRegion();
        }

        private void RefreshTimer_Tick(object sender, EventArgs e)
        {
            DateTime now = DateTime.Now;
            int monthKey = now.Year * 12 + now.Month;
            UsageWindowData data = this.loadUsageWindowData != null ? this.loadUsageWindowData() : null;
            if (data == null)
            {
                return;
            }

            if (monthKey != this.loadedMonthKey)
            {
                this.tabControl.SelectedIndex = 0;
            }

            this.ApplyUsageData(data);
            this.loadedMonthKey = monthKey;
        }

        private void ExportButton_Click(object sender, EventArgs e)
        {
            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Filter = UiLanguage.Get("UsageWindow.CsvFilter", "CSV-Datei (*.csv)|*.csv|Alle Dateien (*.*)|*.*");
                dialog.DefaultExt = "csv";
                dialog.AddExtension = true;
                dialog.FileName = this.BuildDefaultExportFileName();
                dialog.InitialDirectory = AppDomain.CurrentDomain.BaseDirectory;
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                if (!this.exportUsageData(dialog.FileName))
                {
                    MessageBox.Show(
                        this,
                        UiLanguage.Get("UsageWindow.ExportFailed", "Die Verbrauchsdaten konnten nicht exportiert werden."),
                        this.Text,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Warning);
                }
            }
        }

        private string BuildDefaultExportFileName()
        {
            string adapter = string.IsNullOrWhiteSpace(this.adapterDisplayNameForExport) ? "Adapter" : this.adapterDisplayNameForExport;
            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                adapter = adapter.Replace(invalid, '_');
            }

            return "Datenverbrauch_" + adapter + "_" + DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".csv";
        }

        private void ClearButton_Click(object sender, EventArgs e)
        {
            DialogResult result = MessageBox.Show(
                this,
                UiLanguage.Get("UsageWindow.ClearConfirm", "Alle Verbrauchsdaten loeschen? Die Daten werden als Sicherung behalten."),
                this.Text,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (result != DialogResult.Yes)
            {
                return;
            }

            if (!this.clearUsageData())
            {
                MessageBox.Show(
                    this,
                    UiLanguage.Get("UsageWindow.ClearFailed", "Die Verbrauchsdaten konnten nicht geloescht werden."),
                    this.Text,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            this.LoadData();
        }

        private static string MissingValue
        {
            get { return "\u2013"; }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (this.refreshTimer != null)
                {
                    this.refreshTimer.Stop();
                    this.refreshTimer.Dispose();
                }

                this.boldFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}











































