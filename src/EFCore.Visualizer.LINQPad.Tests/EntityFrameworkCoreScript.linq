<Query Kind="Program">
  <!-- References -->
  <Namespace>ExecutionPlanVisualizer</Namespace>
  <Namespace>Microsoft.EntityFrameworkCore</Namespace>
  <Namespace>System.Threading.Tasks</Namespace>
  <Namespace>System.Windows.Forms</Namespace>
</Query>

// The script that LinqPadTests runs with LPRun, for Entity Framework Core. The test puts in the references and the
// database's file name.

void Main()
{
    using var database = new Shop();
    database.Database.EnsureCreated();
    database.Orders.Add(new Order { CustomerId = 3, Status = "paid" });
    database.SaveChanges();

    var query = database.Orders.Where(order => order.CustomerId == 3);

    try
    {
        // What DumpPlan does, step by step, so that each step's result can be printed.
        var assembly = typeof(QueryPlanVisualizer).Assembly;
        var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public;

        assembly.GetType("ExecutionPlanVisualizer.PlanResources").GetMethod("UnpackTemplates").Invoke(null, null);
        var source = assembly.GetType("ExecutionPlanVisualizer.QuerySource").GetMethod("Create").Invoke(null, new object[] { query });
        Console.WriteLine("source=" + source.GetType().Name);

        var sessionType = assembly.GetType("ExecutionPlanVisualizer.PlanSession");
        var session = Activator.CreateInstance(sessionType, source);
        var page = (string)sessionType.GetMethod("ReadPlan").Invoke(session, null);
        var html = File.ReadAllText(page);

        Console.WriteLine("plan names the index=" + html.Contains("IX_Orders_CustomerId"));

        var links = System.Text.RegularExpressions.Regex.Matches(html, "(?:src|href)=\"(file:[^\"]+)\"").Select(match => new Uri(match.Groups[1].Value).LocalPath).ToList();
        Console.WriteLine("templates linked=" + (links.Count > 0 && links.All(File.Exists)));

        Console.WriteLine("browser started=" + ShowsThePage(session, page, flags));
    }
    catch (Exception exception)
    {
        Console.WriteLine("FAILED " + exception);
    }

    // The public way in.
    query.DumpPlan();
}

// Puts the control into a window off the screen, and waits until its browser has the plan's page.
bool ShowsThePage(object session, string page, System.Reflection.BindingFlags flags)
{
    var started = false;

    var thread = new System.Threading.Thread(() =>
    {
        var control = new QueryPlanUserControl { Dock = DockStyle.Fill };
        typeof(QueryPlanUserControl).GetProperty("Session", flags).SetValue(control, session);

        var window = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Location = new System.Drawing.Point(-5000, -5000), FormBorderStyle = FormBorderStyle.None };
        window.Controls.Add(control);
        window.Shown += async (sender, args) =>
        {
            control.DisplayPlan(page);

            for (var i = 0; i < 100 && !started; i++)
            {
                await Task.Delay(200);

                // Read each time: the control replaces its browser when the first one can't start.
                var browser = (Microsoft.Web.WebView2.WinForms.WebView2)typeof(QueryPlanUserControl).GetField("webBrowser", flags).GetValue(control);
                started = browser.CoreWebView2 != null && browser.Source != null && browser.Source.IsFile;
            }

            window.Close();
        };

        Application.Run(window);
    });

    thread.SetApartmentState(System.Threading.ApartmentState.STA);
    thread.Start();
    thread.Join();

    return started;
}

class Order { public int OrderId { get; set; } public int CustomerId { get; set; } public string Status { get; set; } }

class Shop : DbContext
{
    public DbSet<Order> Orders => Set<Order>();
    protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlite(@"Data Source={DatabaseFile};Pooling=False");
    protected override void OnModelCreating(ModelBuilder model) => model.Entity<Order>().HasIndex(order => order.CustomerId);
}
