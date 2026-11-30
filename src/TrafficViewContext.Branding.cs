using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace TrafficView
{
    internal sealed partial class TrafficViewContext
    {
        private static Image LoadCompanyLogoImage()
        {
            return AppStorage.TryLoadCompanyLogoImage();
        }

        private static string GetMenuVersionNumber()
        {
            Version version = typeof(Program).Assembly.GetName().Version;
            if (version == null)
            {
                return "?";
            }

            return string.Format(
                "{0}.{1}.{2:00}",
                version.Major,
                version.Minor,
                version.Build);
        }

        private string GetMenuVersionText()
        {
            return UiLanguage.Format(
                "Menu.VersionFormat",
                "Version {0}",
                this.menuVersionNumber);
        }

        private static string GetAssemblyProductName()
        {
            AssemblyProductAttribute attribute = (AssemblyProductAttribute)Attribute.GetCustomAttribute(
                typeof(Program).Assembly,
                typeof(AssemblyProductAttribute));
            return attribute != null && !string.IsNullOrWhiteSpace(attribute.Product)
                ? attribute.Product
                : "TrafficView";
        }

        private static string GetAssemblyCopyrightText()
        {
            AssemblyCopyrightAttribute attribute = (AssemblyCopyrightAttribute)Attribute.GetCustomAttribute(
                typeof(Program).Assembly,
                typeof(AssemblyCopyrightAttribute));
            return attribute != null && !string.IsNullOrWhiteSpace(attribute.Copyright)
                ? attribute.Copyright
                : string.Empty;
        }

        private ToolStripControlHost CreateCompanyLogoHost(Image logoImage, string versionText)
        {
            if (logoImage == null)
            {
                return null;
            }

            Image trimmedLogoImage = TrimMenuLogoImage(logoImage);
            int logoHeight = Math.Max(40, (int)Math.Round(this.sharedMenu.Font.Height * 2.6D));
            int logoColumnWidth = logoHeight + 6;
            int panelWidth = Math.Max(250, (int)Math.Round(this.sharedMenu.Font.Height * 18D));
            int panelHeight = logoHeight + 12;

            Panel container = new Panel();
            container.Size = new Size(panelWidth, panelHeight);
            container.Margin = Padding.Empty;
            container.Padding = new Padding(8, 6, 10, 6);
            container.BackColor = Color.White;

            TableLayoutPanel panel = new TableLayoutPanel();
            panel.Dock = DockStyle.Fill;
            panel.Margin = Padding.Empty;
            panel.Padding = Padding.Empty;
            panel.BackColor = Color.White;
            panel.ColumnCount = 2;
            panel.RowCount = 1;
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, logoColumnWidth));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Panel logoPanel = new Panel();
            logoPanel.Dock = DockStyle.Fill;
            logoPanel.Margin = Padding.Empty;
            logoPanel.Padding = Padding.Empty;
            logoPanel.BackColor = Color.White;
            logoPanel.Cursor = Cursors.Hand;
            logoPanel.Click += this.CompanyLogo_Click;

            int logoWidth = Math.Min(logoColumnWidth, Math.Max(1, (int)Math.Round(logoHeight * (double)trimmedLogoImage.Width / trimmedLogoImage.Height)));
            PictureBox pictureBox = new PictureBox();
            pictureBox.Location = new Point(0, 0);
            pictureBox.Size = new Size(logoWidth, logoHeight);
            pictureBox.Margin = Padding.Empty;
            pictureBox.Padding = Padding.Empty;
            pictureBox.TabStop = false;
            pictureBox.Image = trimmedLogoImage;
            if (!object.ReferenceEquals(trimmedLogoImage, logoImage))
            {
                pictureBox.Disposed += delegate
                {
                    pictureBox.Image.Dispose();
                };
            }

            pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
            pictureBox.BackColor = Color.White;
            pictureBox.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            pictureBox.Cursor = Cursors.Hand;
            pictureBox.Click += this.CompanyLogo_Click;
            logoPanel.Controls.Add(pictureBox);

            TableLayoutPanel textPanel = new TableLayoutPanel();
            textPanel.Dock = DockStyle.Fill;
            textPanel.Margin = Padding.Empty;
            textPanel.Padding = new Padding(8, 0, 0, 0);
            textPanel.BackColor = Color.White;
            textPanel.Cursor = Cursors.Hand;
            textPanel.ColumnCount = 1;
            textPanel.RowCount = 2;
            textPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            textPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            textPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
            textPanel.Click += this.CompanyLogo_Click;

            Label titleLabel = new Label();
            titleLabel.Dock = DockStyle.Fill;
            titleLabel.AutoSize = false;
            titleLabel.TextAlign = ContentAlignment.BottomLeft;
            titleLabel.Margin = Padding.Empty;
            titleLabel.Text = GetAssemblyProductName();
            titleLabel.ForeColor = Color.FromArgb(35, 35, 35);
            titleLabel.Font = new Font(
                this.sharedMenu.Font.FontFamily,
                this.sharedMenu.Font.Size + 2.0F,
                FontStyle.Bold,
                GraphicsUnit.Point);
            titleLabel.BackColor = Color.White;
            titleLabel.Cursor = Cursors.Hand;
            titleLabel.Click += this.CompanyLogo_Click;

            Label versionLabel = new Label();
            versionLabel.Dock = DockStyle.Fill;
            versionLabel.AutoSize = false;
            versionLabel.TextAlign = ContentAlignment.TopLeft;
            versionLabel.Margin = Padding.Empty;
            versionLabel.Text = string.IsNullOrWhiteSpace(versionText) ? "?" : versionText;
            versionLabel.ForeColor = Color.FromArgb(120, 120, 120);
            versionLabel.Font = new Font(
                this.sharedMenu.Font.FontFamily,
                Math.Max(7.5F, this.sharedMenu.Font.Size - 0.8F),
                FontStyle.Regular,
                GraphicsUnit.Point);
            versionLabel.BackColor = Color.White;
            versionLabel.Cursor = Cursors.Hand;
            versionLabel.Click += this.CompanyLogo_Click;
            this.menuVersionLabel = versionLabel;

            textPanel.Controls.Add(titleLabel, 0, 0);
            textPanel.Controls.Add(versionLabel, 0, 1);
            panel.Controls.Add(logoPanel, 0, 0);
            panel.Controls.Add(textPanel, 1, 0);
            container.Controls.Add(panel);
            container.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (Pen pen = new Pen(Color.FromArgb(236, 236, 236), 1F))
                {
                    e.Graphics.DrawLine(pen, 6, container.Height - 1, container.Width - 6, container.Height - 1);
                }
            };

            ToolStripControlHost host = new ToolStripControlHost(container);
            host.AutoSize = false;
            host.Size = container.Size;
            host.Margin = Padding.Empty;
            host.Padding = Padding.Empty;
            return host;
        }
        private void CompanyLogo_Click(object sender, EventArgs e)
        {
            if (this.sharedMenu != null && this.sharedMenu.Visible)
            {
                this.sharedMenu.Close(ToolStripDropDownCloseReason.ItemClicked);
            }

            this.ShowCompanyLogoWindow();
        }

        private void ShowCompanyLogoWindow()
        {
            if (this.companyLogoImage == null)
            {
                return;
            }

            bool pausePopupTopMost = this.popupForm.Visible;
            if (pausePopupTopMost)
            {
                this.popupForm.SuspendTopMostEnforcement();
            }

            try
            {
                Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
                int maxClientWidth = Math.Max(320, (int)Math.Round(workingArea.Width * 0.9D));
                int maxClientHeight = Math.Max(240, (int)Math.Round(workingArea.Height * 0.9D));
                int clientWidth = Math.Min(this.companyLogoImage.Width, maxClientWidth);
                int clientHeight = Math.Min(this.companyLogoImage.Height, maxClientHeight);
                double imageRatio = (double)this.companyLogoImage.Width / this.companyLogoImage.Height;
                if ((double)clientWidth / clientHeight > imageRatio)
                {
                    clientWidth = Math.Max(1, (int)Math.Round(clientHeight * imageRatio));
                }
                else
                {
                    clientHeight = Math.Max(1, (int)Math.Round(clientWidth / imageRatio));
                }

                int logoAreaHeight = Math.Max(180, (int)Math.Round(clientHeight * 0.55D));
                string productName = GetAssemblyProductName();
                string copyrightText = GetAssemblyCopyrightText();

                using (Form logoForm = new Form())
                using (Panel containerPanel = new Panel())
                using (Panel logoArea = new Panel())
                using (PictureBox pictureBox = new PictureBox())
                using (Panel infoArea = new Panel())
                {
                    logoForm.Text = "LOLO-SOFT";
                    logoForm.FormBorderStyle = FormBorderStyle.Sizable;
                    logoForm.StartPosition = FormStartPosition.CenterScreen;
                    logoForm.ShowInTaskbar = false;
                    logoForm.MaximizeBox = false;
                    logoForm.MinimizeBox = false;
                    logoForm.ControlBox = true;
                    logoForm.KeyPreview = true;
                    logoForm.AutoScaleMode = AutoScaleMode.Dpi;
                    logoForm.Font = this.sharedMenu.Font;
                    logoForm.ClientSize = new Size(clientWidth, clientHeight);
                    logoForm.MinimumSize = new Size(320, 320);
                    logoForm.MaximumSize = new Size(maxClientWidth, maxClientHeight);
                    logoForm.TopMost = true;
                    logoForm.KeyDown += delegate(object s, KeyEventArgs e)
                    {
                        if (e.KeyCode == Keys.Escape)
                        {
                            logoForm.Close();
                        }
                    };

                    containerPanel.Dock = DockStyle.Fill;
                    containerPanel.AutoScroll = false;
                    containerPanel.BackColor = Color.White;
                    containerPanel.Padding = Padding.Empty;

                    logoArea.Dock = DockStyle.Top;
                    logoArea.Height = logoAreaHeight;
                    logoArea.BackColor = Color.White;

                    pictureBox.Dock = DockStyle.Fill;
                    pictureBox.Margin = Padding.Empty;
                    pictureBox.Padding = Padding.Empty;
                    pictureBox.Image = this.companyLogoImage;
                    pictureBox.SizeMode = PictureBoxSizeMode.Zoom;
                    pictureBox.BackColor = Color.White;

                    infoArea.Dock = DockStyle.Fill;
                    infoArea.BackColor = Color.White;

                    Label nameLabel = new Label();
                    nameLabel.Dock = DockStyle.Top;
                    nameLabel.AutoSize = false;
                    nameLabel.Height = Math.Max(30, (int)Math.Round(this.sharedMenu.Font.Height * 2.2D));
                    nameLabel.Text = productName;
                    nameLabel.TextAlign = ContentAlignment.MiddleCenter;
                    nameLabel.Font = new Font(
                        this.sharedMenu.Font.FontFamily,
                        this.sharedMenu.Font.Size + 4F,
                        FontStyle.Bold,
                        GraphicsUnit.Point);
                    nameLabel.BackColor = Color.White;
                    nameLabel.ForeColor = Color.Black;

                    Label versionLabel = new Label();
                    versionLabel.Dock = DockStyle.Top;
                    versionLabel.AutoSize = false;
                    versionLabel.Height = Math.Max(24, (int)Math.Round(this.sharedMenu.Font.Height * 1.6D));
                    versionLabel.Text = this.GetMenuVersionText();
                    versionLabel.TextAlign = ContentAlignment.MiddleCenter;
                    versionLabel.BackColor = Color.White;
                    versionLabel.ForeColor = Color.Black;

                    Label copyrightLabel = new Label();
                    copyrightLabel.Dock = DockStyle.Top;
                    copyrightLabel.AutoSize = false;
                    copyrightLabel.Height = Math.Max(22, (int)Math.Round(this.sharedMenu.Font.Height * 1.4D));
                    copyrightLabel.Text = copyrightText;
                    copyrightLabel.TextAlign = ContentAlignment.MiddleCenter;
                    copyrightLabel.BackColor = Color.White;
                    copyrightLabel.ForeColor = Color.Black;

                    logoArea.Controls.Add(pictureBox);
                    infoArea.Controls.Add(copyrightLabel);
                    infoArea.Controls.Add(versionLabel);
                    infoArea.Controls.Add(nameLabel);
                    containerPanel.Controls.Add(infoArea);
                    containerPanel.Controls.Add(logoArea);
                    logoForm.Controls.Add(containerPanel);

                    logoForm.ShowDialog();
                }
            }
            finally
            {
                if (pausePopupTopMost)
                {
                    this.popupForm.ResumeTopMostEnforcement(false);
                }
            }
        }

        private static Image TrimMenuLogoImage(Image logoImage)
        {
            Bitmap sourceBitmap = logoImage as Bitmap;
            if (sourceBitmap == null)
            {
                return logoImage;
            }

            int minX = sourceBitmap.Width;
            int minY = sourceBitmap.Height;
            int maxX = -1;
            int maxY = -1;

            BitmapData sourceData = sourceBitmap.LockBits(
                new Rectangle(0, 0, sourceBitmap.Width, sourceBitmap.Height),
                ImageLockMode.ReadOnly,
                PixelFormat.Format32bppArgb);
            try
            {
                int stride = Math.Abs(sourceData.Stride);
                byte[] pixels = new byte[stride * sourceBitmap.Height];
                System.Runtime.InteropServices.Marshal.Copy(sourceData.Scan0, pixels, 0, pixels.Length);

                for (int y = 0; y < sourceBitmap.Height; y++)
                {
                    int row = sourceData.Stride >= 0 ? y : (sourceBitmap.Height - 1 - y);
                    for (int x = 0; x < sourceBitmap.Width; x++)
                    {
                        int offset = (row * stride) + (x * 4);
                        byte blue = pixels[offset];
                        byte green = pixels[offset + 1];
                        byte red = pixels[offset + 2];
                        byte alpha = pixels[offset + 3];
                        if (alpha <= 8)
                        {
                            continue;
                        }

                        if (red >= 245 && green >= 245 && blue >= 245)
                        {
                            continue;
                        }

                        if (x < minX)
                        {
                            minX = x;
                        }

                        if (y < minY)
                        {
                            minY = y;
                        }

                        if (x > maxX)
                        {
                            maxX = x;
                        }

                        if (y > maxY)
                        {
                            maxY = y;
                        }
                    }
                }
            }
            finally
            {
                sourceBitmap.UnlockBits(sourceData);
            }

            if (maxX < minX || maxY < minY)
            {
                return logoImage;
            }

            Rectangle cropBounds = Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
            return sourceBitmap.Clone(cropBounds, sourceBitmap.PixelFormat);
        }
    }
}



