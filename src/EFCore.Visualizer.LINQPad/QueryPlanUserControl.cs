using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using LINQPad;
using Microsoft.Web.WebView2.Core;

namespace ExecutionPlanVisualizer
{
    public partial class QueryPlanUserControl : UserControl
    {
        private readonly TemporaryFiles temporaryFiles = new TemporaryFiles();

        private List<MissingIndexDetails> indexes;
        private Task browserReady;

        public QueryPlanUserControl()
        {
            InitializeComponent();
            ArrangeLayout();

            this.Disposed += (sender, args) => temporaryFiles.Dispose();
        }

        /// <summary>
        /// Puts the controls above and below the plan into rows that flow. The designer gives them fixed places,
        /// but their sizes aren't fixed: the buttons' texts depend on the database and on the app that opens its
        /// plan files, and the links appear only after a plan is saved or shared.
        /// </summary>
        private void ArrangeLayout()
        {
            // Opening and saving on the left, sharing at the right edge.
            var fileRow = CreateRow(openPlanButton, savePlanButton, planSavedLabel, planLocationLinkLabel);
            var shareRow = CreateRow(planSharedLabel, planLinkLinkLabel, copyLinkLabel, sharePlanButton);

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

            var footer = CreateRow(githubButton, githubLinkLabel, kofiButton, kofiLinkLabel);
            footer.Dock = DockStyle.Bottom;

            // The buttons with a picture keep the size of their picture.
            githubButton.AutoSize = kofiButton.AutoSize = false;
            githubButton.Padding = kofiButton.Padding = Padding.Empty;

            tabControl.Dock = DockStyle.Fill;

            Controls.Add(header);
            Controls.Add(footer);

            // The filling control is laid out last, in the space the rows leave.
            tabControl.BringToFront();
        }

        private static FlowLayoutPanel CreateRow(params Control[] controls)
        {
            var row = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Margin = Padding.Empty,
                Padding = new Padding(0, 4, 0, 4),
                // Neither top nor bottom: centered in the height of the taller row beside it.
                Anchor = AnchorStyles.Left
            };

            foreach (var control in controls)
            {
                control.AutoSize = true;
                control.Anchor = AnchorStyles.Left;

                if (control is Button button)
                {
                    // As small as its text, not as large as the designer made it.
                    button.AutoSizeMode = AutoSizeMode.GrowAndShrink;
                    button.Padding = new Padding(6, 2, 6, 2);
                }
                row.Controls.Add(control);
            }

            return row;
        }

        private void QueryPlanUserControlLoad(object sender, EventArgs e)
        {
            try
            {
                SetButtonImages();
            }
            catch
            {
                kofiLinkLabel.Visible = true;
                kofiButton.Visible = githubButton.Visible = false;
            }

            var assocQueryString = NativeMethods.AssocQueryString(NativeMethods.AssocStr.Executable, $".{Session.Features.PlanExtension}");

            if (string.IsNullOrEmpty(assocQueryString))
            {
                openPlanButton.Visible = false;
            }
            else
            {
                var fileDescription = FileVersionInfo.GetVersionInfo(assocQueryString).FileDescription;
                openPlanButton.Text = $"Open with {fileDescription}";
            }

            sharePlanButton.Visible = Session.Features.SharePlanWebsite != null;
            sharePlanButton.Text = $"Share Plan on {Session.Features.SharePlanWebsite}";
        }

        private void SetButtonImages()
        {
            kofiButton.Image = PlanResources.LoadImage("kofi.png");
            githubButton.Image = PlanResources.LoadImage("github.png");

            // Room for the button's border around the picture.
            kofiButton.Size = kofiButton.Image.Size + new Size(12, 12);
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

                if (indexes.Count > 0 && tabControl.TabPages.Count == 1)
                {
                    tabControl.TabPages.Add(indexesTabPage);
                }

                if (indexes.Count == 0 && tabControl.TabPages.Count > 1)
                {
                    tabControl.TabPages.Remove(indexesTabPage);
                }

                indexesTabPage.Text = $"{indexes.Count} Missing Index{(indexes.Count > 1 ? "es" : "")}";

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
            // Not the browser's default folder, next to LINQPad's executable, which can be read-only.
            var userDataFolder = Path.Combine(PlanResources.DataFolder, "WebView2");

            var environment = await CoreWebView2Environment.CreateAsync(WebViewFolder, userDataFolder);
            await webBrowser.EnsureCoreWebView2Async(environment);

            // The plan pages follow the browser's color scheme.
            webBrowser.CoreWebView2.Profile.PreferredColorScheme = Util.IsDarkThemeEnabled ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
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
                StartProcess(filename);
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
            copyLinkLabel.Text = "Copy";
            planSharedLabel.Text = "Sharing your plan...";
            copyLinkLabel.Visible = planLinkLinkLabel.Visible = false;

            try
            {
                planLinkLinkLabel.Text = await Session.Features.SharePlanAsync(Session.RawPlan, Session.Query);

                copyLinkLabel.Visible = planLinkLinkLabel.Visible = true;
                planSharedLabel.Text = "Plan Shared.";
            }
            catch (Exception exception)
            {
                copyLinkLabel.Visible = planSharedLabel.Visible = false;
                MessageBox.Show($"Error sharing plan: {exception.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void CopyLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Clipboard.SetText(planLinkLinkLabel.Text);
            copyLinkLabel.Text = "Copied!";
        }

        private void PlanLinkLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            StartProcess(planLinkLinkLabel.Text);
        }

        private void GitHubLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            StartProcess("https://github.com/Giorgi/EFCore.Visualizer");
        }

        private void KofiLinkLabelLinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            StartProcess("https://ko-fi.com/Giorgi");
        }

        private void KofiButtonClick(object sender, EventArgs e)
        {
            StartProcess("https://ko-fi.com/Giorgi");
        }

        private void IndexesDataGridViewDataBindingComplete(object sender, DataGridViewBindingCompleteEventArgs e)
        {
            //http://stackoverflow.com/a/10049887/239438
            for (int i = 0; i < indexesDataGridView.Columns.Count - 1; i++)
            {
                indexesDataGridView.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            }

            indexesDataGridView.Columns[indexesDataGridView.Columns.Count - 2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            for (int i = 0; i < indexesDataGridView.Columns.Count; i++)
            {
                int width = indexesDataGridView.Columns[i].Width;
                indexesDataGridView.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
                indexesDataGridView.Columns[i].Width = width;
            }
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
