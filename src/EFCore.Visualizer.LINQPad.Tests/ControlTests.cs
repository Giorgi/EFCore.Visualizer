using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

namespace ExecutionPlanVisualizer.Tests
{
    /// <summary>
    /// The control as it is before a plan is shown: its layout and its colors. Showing a plan needs the WebView2
    /// browser: LinqPadTests cover that, in LINQPad itself.
    /// </summary>
    [TestClass]
    public class ControlTests
    {
        private static IEnumerable<Control> Descendants(Control control) =>
            control.Controls.Cast<Control>().SelectMany(child => new[] { child }.Concat(Descendants(child)));

        private static T Field<T>(QueryPlanUserControl control, string name) =>
            (T)typeof(QueryPlanUserControl).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(control)!;

        /// <summary>
        /// The control in a window that is shown, off the screen: a control has its layout, and its parts are
        /// visible or not, only once it is shown. Its session has read the plan of a SQLite query.
        /// </summary>
        private sealed class ShownControl : IDisposable
        {
            private readonly SampleDatabase database = SampleDatabase.Create();
            private readonly Form window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new Point(-5000, -5000), FormBorderStyle = FormBorderStyle.None, ClientSize = new Size(1500, 600) };

            public QueryPlanUserControl Control { get; } = new QueryPlanUserControl { Dock = DockStyle.Fill };

            public ShownControl()
            {
                PlanResources.UnpackTemplates();

                var session = new PlanSession(QuerySource.Create(database.OrdersOfCustomer(3)));
                File.Delete(session.ReadPlan());

                Control.Session = session;
                window.Controls.Add(Control);
                window.Show();
            }

            public void Dispose()
            {
                window.Dispose();
                database.Dispose();
            }
        }

        [STATestMethod]
        public void HeaderHasEveryButtonInOneRow()
        {
            using var shown = new ShownControl();
            var control = shown.Control;

            // Without the Share button: SQLite, the database of this plan, has no website to share on.
            Assert.IsFalse(Field<Button>(control, "sharePlanButton").Visible);

            var buttons = new[] { "openPlanButton", "savePlanButton", "starButton", "sponsorButton" }
                .Select(name => Field<Button>(control, name)).ToList();

            var tops = buttons.Select(button => control.RectangleToClient(button.RectangleToScreen(button.ClientRectangle))).ToList();

            // In reading order, none over another, all in the row at the top.
            for (var i = 1; i < tops.Count; i++)
            {
                Assert.IsGreaterThanOrEqualTo(tops[i - 1].Right, tops[i].Left, $"button {i} starts before button {i - 1} ends");
            }

            Assert.IsTrue(tops.All(bounds => bounds.Bottom <= 60), "a button is below the first row");
        }

        [STATestMethod]
        public void SponsorButtonIsAtTheRightEdge()
        {
            using var shown = new ShownControl();
            var control = shown.Control;

            var sponsor = Field<Button>(control, "sponsorButton");
            var right = control.RectangleToClient(sponsor.RectangleToScreen(sponsor.ClientRectangle)).Right;

            // The control's own width, not the window's 1500: Windows makes a window at most about as wide as the screen,
            // and a CI runner's screen is 1024 wide.
            Assert.IsGreaterThan(control.ClientSize.Width - 30, right);
        }

        [STATestMethod]
        public void PlanHasTheWholeSpaceUntilThereAreMissingIndexes()
        {
            using var control = new QueryPlanUserControl();

            Assert.IsEmpty(Descendants(control).OfType<TabControl>());
            Assert.IsFalse(Field<CheckBox>(control, "indexesToggle").Visible);
            Assert.IsFalse(Field<Panel>(control, "indexesPanel").Visible);
        }

        [STATestMethod]
        public void MissingIndexButtonSwitchesBetweenThePlanAndTheIndexes()
        {
            using var shown = new ShownControl();
            var control = shown.Control;

            var toggle = Field<CheckBox>(control, "indexesToggle");
            var plan = Field<Panel>(control, "planPanel");
            var indexes = Field<Panel>(control, "indexesPanel");

            toggle.Checked = true;
            Assert.IsTrue(indexes.Visible);
            Assert.IsFalse(plan.Visible);

            toggle.Checked = false;
            Assert.IsFalse(indexes.Visible);
            Assert.IsTrue(plan.Visible);
        }

        [STATestMethod]
        public void DarkThemeColorsTheControlItsButtonsAndItsGrid()
        {
            using var control = new QueryPlanUserControl();

            typeof(QueryPlanUserControl).GetMethod("ApplyTheme", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(control, [true]);

            static bool IsDark(Color color) => color.GetBrightness() < 0.3;

            Assert.IsTrue(IsDark(control.BackColor));
            Assert.IsFalse(IsDark(control.ForeColor));

            foreach (var button in Descendants(control).OfType<ButtonBase>())
            {
                Assert.AreEqual(FlatStyle.Flat, button.FlatStyle, button.Name);
                Assert.IsTrue(IsDark(button.BackColor), button.Name);
            }

            var grid = Field<DataGridView>(control, "indexesDataGridView");

            Assert.IsTrue(IsDark(grid.BackgroundColor));
            Assert.IsTrue(IsDark(grid.DefaultCellStyle.BackColor));
        }

        [STATestMethod]
        public void LightThemeKeepsTheColorsOfWindows()
        {
            using var control = new QueryPlanUserControl();

            Assert.AreEqual(SystemColors.Control, control.BackColor);
            Assert.IsTrue(Descendants(control).OfType<Button>().All(button => button.FlatStyle == FlatStyle.Standard));
        }
    }
}
