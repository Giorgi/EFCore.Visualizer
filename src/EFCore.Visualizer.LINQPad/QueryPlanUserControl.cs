using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using LINQPad;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ExecutionPlanVisualizer
{
    public partial class QueryPlanUserControl : UserControl
    {
        private readonly TemporaryFiles temporaryFiles = new TemporaryFiles();

        private List<MissingIndexDetails> indexes;
        private Task browserReady;
        private readonly ToolTip toolTip = new ToolTip();

        // Made here and not in the designer, like the rest of the header's layout.
        private readonly Button copyLinkButton = new Button { UseVisualStyleBackColor = true, Visible = false };
        private readonly Button starButton = new Button { Text = "Star", UseVisualStyleBackColor = true };

        // The plan and the missing indexes take turns in the space below the header. The button that switches between
        // them shows only when there are missing indexes.
        private readonly Panel planPanel = new Panel { Dock = DockStyle.Fill };
        private readonly Panel indexesPanel = new Panel { Dock = DockStyle.Fill, Visible = false };
        private readonly CheckBox indexesToggle = new CheckBox { Appearance = Appearance.Button, TextAlign = ContentAlignment.MiddleCenter, UseVisualStyleBackColor = true, Visible = false };

        private bool darkTheme;

        public QueryPlanUserControl()
        {
            InitializeComponent();
            ArrangeLayout();
            ApplyTheme(Util.IsDarkThemeEnabled);

            this.Disposed += (sender, args) =>
            {
                temporaryFiles.Dispose();
                toolTip.Dispose();
            };
        }

        /// <summary>
        /// Puts the controls into one row above the plan, in groups that flow. The designer gives them fixed places,
        /// but their sizes aren't fixed: the buttons' texts depend on the database and on the app that opens its
        /// plan files, and the links appear only after a plan is saved or shared.
        /// </summary>
        private void ArrangeLayout()
        {
            // Opening and saving on the left. Sharing and the project's links at the right edge.
            var fileRow = CreateRow(openPlanButton, savePlanButton, indexesToggle, planSavedLabel, planLocationLinkLabel);
            var shareRow = CreateRow(planSharedLabel, planLinkLinkLabel, copyLinkButton, sharePlanButton, starButton, sponsorButton);

            // Apart from the Share button: the link and its Copy button are the result of sharing, not more buttons.
            copyLinkButton.Margin = new Padding(3, 3, 16, 3);
            copyLinkButton.Click += CopyLinkButtonClick;

            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2,
                RowCount = 1
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.Controls.Add(fileRow, 0, 0);
            header.Controls.Add(shareRow, 1, 0);

            starButton.Click += (sender, args) => StartProcess("https://github.com/Giorgi/EFCore.Visualizer");
            toolTip.SetToolTip(starButton, "Star the project on GitHub");
            toolTip.SetToolTip(sponsorButton, "Sponsor the project on GitHub");

            ArrangeViews();

            Controls.Add(header);
            Controls.Add(planPanel);
            Controls.Add(indexesPanel);

            // The filling controls are laid out last, in the space the header leaves.
            planPanel.BringToFront();
            indexesPanel.BringToFront();
        }

        /// <summary>
        /// Moves the plan and the missing indexes out of the designer's tabs into two panels. A tab control spends
        /// a row on its tabs even when there is one, and its tabs can't be drawn in the colors of the dark theme.
        /// </summary>
        private void ArrangeViews()
        {
            ArrangeIndexes();

            planPanel.Controls.Add(webBrowser);

            Controls.Remove(tabControl);
            tabControl.Dispose();

            toolTip.SetToolTip(indexesToggle, "Show the indexes that would make the query faster, or the plan again");
            indexesToggle.CheckedChanged += (sender, args) =>
            {
                indexesPanel.Visible = indexesToggle.Checked;
                planPanel.Visible = !indexesToggle.Checked;
            };
        }

        /// <summary>
        /// The colors of LINQPad's dark theme. By itself, WinForms draws in the colors of the light theme of Windows.
        /// The plan page follows the theme too: see <see cref="InitializeBrowserAsync(string)"/>.
        /// </summary>
        private void ApplyTheme(bool dark)
        {
            darkTheme = dark;

            if (!dark)
            {
                return;
            }

            var back = Color.FromArgb(32, 32, 32);
            var fore = Color.FromArgb(241, 241, 241);
            var buttonBack = Color.FromArgb(51, 51, 51);
            var border = Color.FromArgb(96, 96, 96);
            var link = Color.FromArgb(110, 170, 255);
            var selected = Color.FromArgb(0, 84, 153);

            BackColor = back;
            ForeColor = fore;

            // Panels and labels take the colors of what they are in. Buttons, links and the grid have their own.
            var controls = new Queue<Control>(new Control[] { this });
            while (controls.Count > 0)
            {
                var control = controls.Dequeue();

                foreach (Control child in control.Controls)
                {
                    controls.Enqueue(child);
                }

                if (control is ButtonBase button)
                {
                    button.FlatStyle = FlatStyle.Flat;
                    button.BackColor = buttonBack;
                    button.ForeColor = fore;
                    button.FlatAppearance.BorderColor = border;
                    button.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 70, 70);
                    button.FlatAppearance.MouseDownBackColor = Color.FromArgb(85, 85, 85);
                    button.FlatAppearance.CheckedBackColor = selected;
                }
                else if (control is LinkLabel linkLabel)
                {
                    linkLabel.LinkColor = linkLabel.VisitedLinkColor = link;
                    linkLabel.ActiveLinkColor = fore;
                }
            }

            indexesDataGridView.EnableHeadersVisualStyles = false;
            indexesDataGridView.BackgroundColor = back;
            indexesDataGridView.GridColor = border;
            indexesDataGridView.DefaultCellStyle.BackColor = back;
            indexesDataGridView.DefaultCellStyle.ForeColor = fore;
            indexesDataGridView.DefaultCellStyle.SelectionBackColor = selected;
            indexesDataGridView.DefaultCellStyle.SelectionForeColor = fore;
            indexesDataGridView.ColumnHeadersDefaultCellStyle.BackColor = buttonBack;
            indexesDataGridView.ColumnHeadersDefaultCellStyle.ForeColor = fore;
            indexesDataGridView.RowHeadersDefaultCellStyle.BackColor = buttonBack;
            createIndexColumn.FlatStyle = FlatStyle.Flat;
            createIndexColumn.DefaultCellStyle.BackColor = buttonBack;

            // What shows until the page has loaded.
            webBrowser.DefaultBackgroundColor = back;
        }

        /// <summary>
        /// The missing indexes fill their panel, in rows high enough for the Create Index button, with the progress
        /// of creating an index below them.
        /// </summary>
        private void ArrangeIndexes()
        {
            var progress = CreateRow(indexLabel, indexProgressBar);
            progress.Dock = DockStyle.Bottom;
            indexProgressBar.AutoSize = false;

            indexesDataGridView.Dock = DockStyle.Fill;
            indexesDataGridView.BackgroundColor = SystemColors.Window;
            indexesDataGridView.BorderStyle = BorderStyle.None;

            // Rows are made from the template, so it is set before the first plan fills the grid.
            indexesDataGridView.RowTemplate.Height = Font.Height + 18;
            createIndexColumn.DefaultCellStyle.Padding = new Padding(6, 4, 6, 4);
            createIndexColumn.Width = TextRenderer.MeasureText(createIndexColumn.Text, Font).Width + 44;

            indexesPanel.Controls.Add(progress);
            indexesPanel.Controls.Add(indexesDataGridView);
            indexesDataGridView.BringToFront();
        }

        private static FlowLayoutPanel CreateRow(params Control[] controls)
        {
            var row = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                // One line: a group that wraps makes the header twice as high.
                WrapContents = false,
                Margin = Padding.Empty,
                Padding = new Padding(0, 4, 0, 4),
                // Neither top nor bottom: centered in the height of the taller row beside it.
                Anchor = AnchorStyles.Left
            };

            foreach (var control in controls)
            {
                control.AutoSize = true;
                control.Anchor = AnchorStyles.Left;

                if (control is ButtonBase anyButton)
                {
                    anyButton.Padding = new Padding(6, 2, 6, 2);
                }

                if (control is Button button)
                {
                    // As small as its text, not as large as the designer made it.
                    button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                }
                row.Controls.Add(control);
            }

            return row;
        }

        private void QueryPlanUserControlLoad(object sender, EventArgs e)
        {
            // Both pictures are as high as the buttons' text.
            var logoSize = sponsorButton.Font.Height;

            starButton.Image = DrawStar(logoSize);
            starButton.TextImageRelation = TextImageRelation.ImageBeforeText;

            // Windows' own icons: OpenWith, Save and Share.
            SetIcon(openPlanButton, '', logoSize);
            SetIcon(savePlanButton, '', logoSize);
            SetIcon(sharePlanButton, '', logoSize);
            ShowCopyLinkIcon(copied: false);

            try
            {
                // The GitHub logo before "Sponsor".
                using var logo = PlanResources.LoadImage("github.png");

                var sponsorLogo = new Bitmap(logo, logoSize, logoSize);

                if (darkTheme)
                {
                    // The logo is black. Each pixel keeps how opaque it is and takes the color of the text.
                    for (var y = 0; y < sponsorLogo.Height; y++)
                    {
                        for (var x = 0; x < sponsorLogo.Width; x++)
                        {
                            sponsorLogo.SetPixel(x, y, Color.FromArgb(sponsorLogo.GetPixel(x, y).A, sponsorButton.ForeColor));
                        }
                    }
                }

                sponsorButton.Image = sponsorLogo;
                sponsorButton.TextImageRelation = TextImageRelation.ImageBeforeText;
                sponsorButton.Text = "Sponsor";
            }
            catch
            {
                // The button keeps its text, with a heart for a logo.
            }

            var assocQueryString = NativeMethods.AssocQueryString(NativeMethods.AssocStr.Executable, $".{Session.Features.PlanExtension}");

            if (string.IsNullOrEmpty(assocQueryString))
            {
                openPlanButton.Visible = false;
            }
            else
            {
                var fileDescription = FileVersionInfo.GetVersionInfo(assocQueryString).FileDescription;
                // Shorter, for the app that most plans open with.
                openPlanButton.Text = $"Open with {fileDescription?.Replace("SQL Server Management Studio", "SSMS")}";
            }

            sharePlanButton.Visible = Session.Features.SharePlanWebsite != null;
            // The website without "https://www." and the last "/", which only make the button longer.
            var website = Session.Features.SharePlanWebsite?.Replace("https://", "").Replace("www.", "").TrimEnd('/');
            sharePlanButton.Text = $"Share Plan on {website}";
        }

        /// <summary>The Copy icon, or a check mark once the link is copied. Without the icon font, the same in words.</summary>
        private void ShowCopyLinkIcon(bool copied)
        {
            copyLinkButton.Image?.Dispose();
            copyLinkButton.Image = null;

            SetIcon(copyLinkButton, copied ? '' : '', sponsorButton.Font.Height);

            copyLinkButton.Text = copyLinkButton.Image == null ? (copied ? "Copied!" : "Copy") : "";
            toolTip.SetToolTip(copyLinkButton, copied ? "Copied" : "Copy the link");
        }

        /// <summary>
        /// Puts an icon of Windows' icon font before the button's text. Windows 11 has Segoe Fluent Icons and
        /// Windows 10 has Segoe MDL2 Assets, with the same icons at the same codes. Without either, the button
        /// stays as it is.
        /// </summary>
        private static void SetIcon(ButtonBase button, char icon, int size)
        {
            foreach (var fontName in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
            {
                using var font = new Font(fontName, size, FontStyle.Regular, GraphicsUnit.Pixel);

                // A font that isn't installed is replaced by a default one, which has no icons.
                if (font.Name != fontName)
                {
                    continue;
                }

                var image = new Bitmap(size, size);

                using (var graphics = Graphics.FromImage(image))
                using (var brush = new SolidBrush(button.ForeColor))
                using (var format = new StringFormat(StringFormatFlags.NoClip) { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                    // Centered on a point, not laid out in the picture's rectangle: a line that is a fraction of a
                    // pixel higher than the rectangle isn't drawn at all, which happens at some display scalings.
                    graphics.DrawString(icon.ToString(), font, brush, size / 2f, size / 2f, format);
                }

                button.Image = image;
                button.TextImageRelation = TextImageRelation.ImageBeforeText;
                return;
            }
        }

        /// <summary>A star in the yellow of a starred repository on GitHub.</summary>
        private static Bitmap DrawStar(int size)
        {
            var points = new PointF[10];
            var center = size / 2f;

            for (var i = 0; i < points.Length; i++)
            {
                // Outer and inner corners in turn, from the top.
                var radius = i % 2 == 0 ? center : center * 0.42f;
                var angle = -Math.PI / 2 + i * Math.PI / 5;

                points[i] = new PointF(center + radius * (float)Math.Cos(angle), center + radius * (float)Math.Sin(angle));
            }

            var star = new Bitmap(size, size);

            using var graphics = Graphics.FromImage(star);
            using var brush = new SolidBrush(Color.FromArgb(0xEA, 0xC5, 0x4F));

            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.FillPolygon(brush, points);

            return star;
        }

        /// <summary>The folder of a browser that LINQPad brings with it, or null for the installed WebView2 Runtime.</summary>
        internal string WebViewFolder { get; set; }

        internal PlanSession Session { get; set; }

        /// <summary>
        /// Shows the page of the plan that <see cref="Session"/> has just read, and the plan's missing indexes.
        /// The control deletes the page file.
        /// </summary>
        public async void DisplayPlan(string planPageFile)
        {
            temporaryFiles.AddFile(planPageFile);

            try
            {
                indexes = Session.Features.GetMissingIndexes(Session.RawPlan);

                indexesToggle.Text = $"{indexes.Count} Missing Index{(indexes.Count > 1 ? "es" : "")}";
                indexesToggle.Visible = indexes.Count > 0;

                // A check box that looks like a button doesn't size itself to its text as a button does.
                indexesToggle.AutoSize = false;
                indexesToggle.Size = new Size(TextRenderer.MeasureText(indexesToggle.Text, indexesToggle.Font).Width + 28, savePlanButton.Height);

                if (indexes.Count == 0)
                {
                    // Back to the plan, for example after the last missing index was created.
                    indexesToggle.Checked = false;
                }

                indexesDataGridView.DataSource = indexes;
                indexesDataGridView.ResetBindings();

                await (browserReady ??= InitializeBrowserAsync());

                webBrowser.CoreWebView2.Navigate(new Uri(planPageFile).AbsoluteUri);
            }
            catch (Exception exception)
            {
                MessageBox.Show($"Cannot show execution plan. {exception.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private async Task InitializeBrowserAsync()
        {
            try
            {
                await InitializeBrowserAsync(BrowserData.SharedFolder);
            }
            catch (COMException exception) when (exception.HResult == BrowserData.FolderInUseError)
            {
                // The browser didn't start, and a WebView2 control starts only once: a new control takes its place.
                var failedBrowser = webBrowser;
                webBrowser = new WebView2 { Dock = DockStyle.Fill };

                planPanel.Controls.Remove(failedBrowser);
                planPanel.Controls.Add(webBrowser);

                if (darkTheme)
                {
                    webBrowser.DefaultBackgroundColor = BackColor;
                }
                failedBrowser.Dispose();

                await InitializeBrowserAsync(BrowserData.CreateOwnFolder());
            }
        }

        private async Task InitializeBrowserAsync(string userDataFolder)
        {
            var environment = await CoreWebView2Environment.CreateAsync(WebViewFolder, userDataFolder);
            await webBrowser.EnsureCoreWebView2Async(environment);

            // The plan pages follow the browser's color scheme.
            webBrowser.CoreWebView2.Profile.PreferredColorScheme = darkTheme ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
        }

        private void StartProcess(string fileName)
        {
            Process.Start(new ProcessStartInfo(fileName)
            {
                UseShellExecute = true
            });
        }

        private void OpenPlanButtonClick(object sender, EventArgs e)
        {
            var filename = planLocationLinkLabel.Text;
            if (!File.Exists(filename))
            {
                var tempFile = Path.GetTempFileName();
                temporaryFiles.AddFile(tempFile);

                filename = Path.ChangeExtension(tempFile, Session.Features.PlanExtension);
                File.WriteAllText(filename, Session.RawPlan);
                temporaryFiles.AddFile(filename);
            }

            try
            {
                var application = NativeMethods.AssocQueryString(NativeMethods.AssocStr.Executable, $".{Session.Features.PlanExtension}");

                if (ManagementStudio.Is(application))
                {
                    // With the query's server and database, so that Management Studio is connected to them.
                    ManagementStudio.Open(application, filename, Session.Connection);
                }
                else
                {
                    StartProcess(filename);
                }
            }
            catch (Exception exception)
            {
                MessageBox.Show($"Cannot open execution plan. {exception.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SavePlanButtonClick(object sender, EventArgs e)
        {
            savePlanFileDialog.Filter = Session.Features.PlanSaveDialogFilter;

            if (savePlanFileDialog.ShowDialog() == DialogResult.OK)
            {
                File.WriteAllText(savePlanFileDialog.FileName, Session.RawPlan);

                planLocationLinkLabel.Text = savePlanFileDialog.FileName;
                planSavedLabel.Visible = planLocationLinkLabel.Visible = true;
            }
        }

        private void PlanLocationLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Process.Start("explorer.exe", $"/select,\"{planLocationLinkLabel.Text}\"");
        }

        private async void SharePlanButtonClick(object sender, EventArgs e)
        {
            if (MessageBox.Show($"Warning: Your execution plan, including its query and parameters, will be immediately sent to {Session.Features.SharePlanWebsite} and stored in its database for sharing. Please review your query to make sure it doesn't contain sensitive data."
                                   + $"{Environment.NewLine}{Environment.NewLine}Do you want to continue?",
                                "Continue", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            planSharedLabel.Visible = true;
            ShowCopyLinkIcon(copied: false);
            planSharedLabel.Text = "Sharing your plan...";
            copyLinkButton.Visible = planLinkLinkLabel.Visible = false;

            try
            {
                planLinkLinkLabel.Text = await Session.Features.SharePlanAsync(Session.RawPlan, Session.Query);

                copyLinkButton.Visible = planLinkLinkLabel.Visible = true;
                planSharedLabel.Text = "Plan Shared.";
            }
            catch (Exception exception)
            {
                copyLinkButton.Visible = planSharedLabel.Visible = false;
                MessageBox.Show($"Error sharing plan: {exception.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CopyLinkButtonClick(object sender, EventArgs e)
        {
            Clipboard.SetText(planLinkLinkLabel.Text);
            ShowCopyLinkIcon(copied: true);
        }

        private void PlanLinkLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            StartProcess(planLinkLinkLabel.Text);
        }

        private void SponsorButtonClick(object sender, EventArgs e)
        {
            StartProcess("https://github.com/sponsors/Giorgi/");
        }

        private void IndexesDataGridViewDataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            // Each column as wide as its content, and the script in the rest of the grid's width. The grid keeps
            // sizing them: it is filled while its panel is hidden, when it has no width to divide yet.
            foreach (DataGridViewColumn column in indexesDataGridView.Columns)
            {
                column.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            }

            scriptDataGridViewTextBoxColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            createIndexColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;

            // No cell stands out before the user picks one.
            indexesDataGridView.ClearSelection();
        }

        private async void IndexesDataGridViewCellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            //http://stackoverflow.com/a/13687844/239438
            if (!(indexesDataGridView.Columns[e.ColumnIndex] is DataGridViewButtonColumn) || e.RowIndex < 0)
            {
                return;
            }

            if (MessageBox.Show("Do you really want to create this index?", "Confirm",
                                MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            {
                return;
            }

            var script = indexes[e.RowIndex].Script;

            try
            {
                indexesDataGridView.Enabled = false;
                indexProgressBar.Visible = indexLabel.Visible = true;

                await Session.CreateIndexAsync(script);

                if (MessageBox.Show("Index created. Refresh query plan?", "",
                                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    DisplayPlan(Session.ReadPlan());
                }
            }
            catch (Exception exception)
            {
                MessageBox.Show($"Cannot create index. {exception.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }

            indexesDataGridView.Enabled = true;
            indexProgressBar.Visible = indexLabel.Visible = false;
        }
    }
}
