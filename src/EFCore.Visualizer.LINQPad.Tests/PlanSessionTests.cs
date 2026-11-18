using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace ExecutionPlanVisualizer.Tests
{
    /// <summary>
    /// A plan read from a real database, SQLite, through EFCore.Visualizer.Core. The templates are unpacked where a
    /// script's run unpacks them: the LINQPadQueryVisualizer folder in the user's local application data.
    /// </summary>
    [TestClass]
    public class PlanSessionTests
    {
        private SampleDatabase database = null!;
        private PlanSession session = null!;
        private readonly List<string> pages = [];

        [TestInitialize]
        public void Initialize()
        {
            PlanResources.UnpackTemplates();

            database = SampleDatabase.Create();
            session = new PlanSession(QuerySource.Create(database.OrdersOfCustomer(3)));
        }

        [TestCleanup]
        public void Cleanup()
        {
            pages.ForEach(File.Delete);
            database.Dispose();
        }

        private string ReadPlan()
        {
            var page = session.ReadPlan();
            pages.Add(page);
            return page;
        }

        [TestMethod]
        public void ReadPlanWritesThePlanPage()
        {
            var page = ReadPlan();

            Assert.IsTrue(File.Exists(page), page);
            Assert.AreEqual(Path.GetTempPath().TrimEnd('\\'), Path.GetDirectoryName(page));

            // SQLite's plan names the index it searches.
            StringAssert.Contains(File.ReadAllText(page), "IX_Orders_CustomerId");
        }

        [TestMethod]
        public void PlanPageLinksToTheUnpackedTemplates()
        {
            var links = Regex.Matches(File.ReadAllText(ReadPlan()), "(?:src|href)=\"(file:[^\"]+)\"").Select(match => new Uri(match.Groups[1].Value).LocalPath).ToList();

            Assert.IsNotEmpty(links);

            foreach (var link in links)
            {
                Assert.IsTrue(File.Exists(link), link);
                StringAssert.StartsWith(link, PlanResources.DataFolder);
            }
        }

        [TestMethod]
        public void ReadPlanKeepsWhatTheControlNeedsLater()
        {
            ReadPlan();

            StringAssert.Contains(session.RawPlan, "IX_Orders_CustomerId");
            StringAssert.Contains(session.Query, "SELECT");
            Assert.AreEqual("html", session.Features.PlanExtension);
            Assert.AreSame(database.Database.GetDbConnection(), session.Connection);
        }

        [TestMethod]
        public void ReadPlanLeavesTheConnectionClosedAsItFoundIt()
        {
            ReadPlan();

            Assert.AreEqual(ConnectionState.Closed, session.Connection.State);
        }

        [TestMethod]
        public void ReadPlanLeavesAnOpenConnectionOpen()
        {
            database.Database.OpenConnection();

            ReadPlan();

            Assert.AreEqual(ConnectionState.Open, session.Connection.State);
        }

        [TestMethod]
        public void PlanCanBeReadAgain()
        {
            var first = ReadPlan();
            var second = ReadPlan();

            Assert.AreNotEqual(first, second);
            Assert.IsTrue(File.Exists(first));
            Assert.IsTrue(File.Exists(second));
        }

        [TestMethod]
        public async Task CreateIndexRunsTheScriptOnTheQuerysConnection()
        {
            ReadPlan();

            await session.CreateIndexAsync("CREATE INDEX IX_Orders_Status ON Orders (Status)");

            Assert.AreEqual(1, database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS Value FROM sqlite_master WHERE name = 'IX_Orders_Status'").AsEnumerable().Single());
            Assert.AreEqual(ConnectionState.Closed, session.Connection.State);
        }
    }
}
