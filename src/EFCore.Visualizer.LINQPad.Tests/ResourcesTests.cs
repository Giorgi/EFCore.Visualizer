using IQueryableObjectSource;

namespace ExecutionPlanVisualizer.Tests
{
    [TestClass]
    public class ResourcesTests
    {
        [TestMethod]
        public void TemplatesOfEveryDatabaseAreUnpackedWhereCoreLooksForThem()
        {
            PlanResources.UnpackTemplates();

            var templates = QueryPlanHelper.ResourcesLocation;

            StringAssert.StartsWith(templates, PlanResources.DataFolder);

            foreach (var file in new[]
                     {
                         @"Common\template.html", @"Common\highlight.min.js",
                         @"SqlServer\template.html", @"SqlServer\qp.min.js", @"SqlServer\qp.css",
                         @"Postgres\template.html", @"Postgres\pev2.umd.js", @"Postgres\vue.global.prod.js",
                         @"Oracle\template.html",
                         @"SQLite\template.html",
                         "ThirdPartyNotices.txt"
                     })
            {
                var unpacked = new FileInfo(Path.Combine(templates, file));

                Assert.IsTrue(unpacked.Exists, file);
                Assert.IsGreaterThan(0, unpacked.Length, file);
            }
        }

        [TestMethod]
        public void UnpackedTemplateIsTheOneInTheDll()
        {
            PlanResources.UnpackTemplates();

            using var embedded = typeof(PlanResources).Assembly.GetManifestResourceStream("Resources/SqlServer/template.html")!;
            using var reader = new StreamReader(embedded);

            Assert.AreEqual(reader.ReadToEnd(), File.ReadAllText(Path.Combine(QueryPlanHelper.ResourcesLocation, "SqlServer", "template.html")));
        }

        [TestMethod]
        public void GitHubLogoIsInTheDll()
        {
            using var logo = PlanResources.LoadImage("github.png");

            Assert.AreEqual(logo.Width, logo.Height);
            Assert.IsGreaterThan(0, logo.Width);
        }

        [TestMethod]
        public void BrowserDataIsInAFolderOfItsOwnForEachLinqPad()
        {
            var parent = Path.GetDirectoryName(BrowserData.SharedFolder);

            Assert.AreEqual(Path.Combine(PlanResources.DataFolder, "WebView2"), parent);
            Assert.IsFalse(string.IsNullOrEmpty(Path.GetFileName(BrowserData.SharedFolder)));
        }

        [TestMethod]
        public void OwnBrowserDataFolderIsNamedAfterTheProcessAndCleansUpAfterEndedOnes()
        {
            var root = Path.Combine(PlanResources.DataFolder, "WebView2");

            // No process has this id: ids are multiples of 4.
            var leftover = Directory.CreateDirectory(Path.Combine(root, "process-2147483646"));
            File.WriteAllText(Path.Combine(leftover.FullName, "Local State"), "{}");

            var own = BrowserData.CreateOwnFolder();

            Assert.AreEqual(Path.Combine(root, $"process-{Environment.ProcessId}"), own);
            Assert.IsFalse(Directory.Exists(leftover.FullName));
        }
    }
}
