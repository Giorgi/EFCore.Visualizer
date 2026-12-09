using System.Globalization;

namespace ExecutionPlanVisualizer.Tests
{
    [TestClass]
    public class DatabaseFeaturesTests
    {
        private const string PlanWithMissingIndex = """
            <ShowPlanXML xmlns="http://schemas.microsoft.com/sqlserver/2004/07/showplan" Version="1.564">
              <BatchSequence><Batch><Statements><StmtSimple><QueryPlan>
                <MissingIndexes>
                  <MissingIndexGroup Impact="99.9464">
                    <MissingIndex Database="[Shop]" Schema="[dbo]" Table="[Orders]">
                      <ColumnGroup Usage="EQUALITY"><Column Name="[CustomerId]" ColumnId="2" /></ColumnGroup>
                      <ColumnGroup Usage="INEQUALITY"><Column Name="[PlacedOn]" ColumnId="5" /></ColumnGroup>
                      <ColumnGroup Usage="INCLUDE"><Column Name="[Status]" ColumnId="3" /><Column Name="[Total]" ColumnId="4" /></ColumnGroup>
                    </MissingIndex>
                  </MissingIndexGroup>
                </MissingIndexes>
              </QueryPlan></StmtSimple></Statements></Batch></BatchSequence>
            </ShowPlanXML>
            """;

        private const string PlanWithoutMissingIndex = """
            <ShowPlanXML xmlns="http://schemas.microsoft.com/sqlserver/2004/07/showplan" Version="1.564">
              <BatchSequence><Batch><Statements><StmtSimple><QueryPlan /></StmtSimple></Statements></Batch></BatchSequence>
            </ShowPlanXML>
            """;

        // The template folders of EFCore.Visualizer.Core.
        [TestMethod]
        [DataRow("SQLite")]
        [DataRow("MySQL")]
        public void HtmlTreePlansAreSavedAsHtmlWithNowhereToShare(string database)
        {
            var features = DatabaseFeatures.For(database);

            Assert.AreEqual("html", features.PlanExtension);
            Assert.IsNull(features.SharePlanWebsite);
        }

        [TestMethod]
        public void SqlServerAndPostgresPlansCanBeShared()
        {
            Assert.IsInstanceOfType<SqlServerFeatures>(DatabaseFeatures.For("SqlServer"));
            Assert.IsInstanceOfType<PostgresFeatures>(DatabaseFeatures.For("Postgres"));
        }

        [TestMethod]
        public void OraclePlansAreText()
        {
            var features = DatabaseFeatures.For("Oracle");

            Assert.AreEqual("txt", features.PlanExtension);
            Assert.IsNull(features.SharePlanWebsite);
        }

        [TestMethod]
        public void MissingIndexIsReadFromASqlServerPlan()
        {
            var index = new SqlServerFeatures().GetMissingIndexes(PlanWithMissingIndex).Single();

            Assert.AreEqual(99.9464, index.Impact);
            Assert.AreEqual("[Shop]", index.Database);
            Assert.AreEqual("[dbo]", index.Schema);
            Assert.AreEqual("[Orders]", index.Table);

            // Equality columns first, then inequality columns: the order that makes the index usable.
            Assert.MatchesRegex(
                @"^CREATE NONCLUSTERED INDEX \[IX_Orders_\d{8}_\d{6}_\d{3}\] ON \[Shop\]\.\[dbo\]\.\[Orders\] \(\[CustomerId\],\[PlacedOn\]\) INCLUDE \(\[Status\],\[Total\]\)$",
                index.Script);
        }

        [TestMethod]
        public void MissingIndexImpactIsReadTheSameInACultureWithADecimalComma()
        {
            var culture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");

                Assert.AreEqual(99.9464, new SqlServerFeatures().GetMissingIndexes(PlanWithMissingIndex).Single().Impact);
            }
            finally
            {
                CultureInfo.CurrentCulture = culture;
            }
        }

        [TestMethod]
        public void PlanWithoutMissingIndexesHasNone()
        {
            Assert.IsEmpty(new SqlServerFeatures().GetMissingIndexes(PlanWithoutMissingIndex));
        }
    }
}
