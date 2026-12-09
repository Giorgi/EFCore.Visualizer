namespace ExecutionPlanVisualizer.Tests
{
    [TestClass]
    public class QuerySourceTests
    {
        [TestMethod]
        public void EntityFrameworkCoreQueryGivesItsCommandAndSql()
        {
            using var database = SampleDatabase.Create();

            var source = QuerySource.Create(database.OrdersOfCustomer(3));

            Assert.IsInstanceOfType<EFCoreQuerySource>(source);

            using var command = source.CreateCommand();

            Assert.AreEqual("Microsoft.Data.Sqlite.SqliteCommand", command.GetType().FullName);
            StringAssert.Contains(command.CommandText, "\"Orders\"");

            // EF Core's ToQueryString: the SQL with the parameter's value in a comment above it.
            var queryString = source.GetQueryString(command);
            StringAssert.Contains(queryString, "customerId");
            StringAssert.Contains(queryString, "SELECT");
        }

        [TestMethod]
        public void QueryOverObjectsIsNotSupported()
        {
            Assert.IsNull(QuerySource.Create(new[] { 1, 2, 3 }.AsQueryable()));
        }
    }
}
