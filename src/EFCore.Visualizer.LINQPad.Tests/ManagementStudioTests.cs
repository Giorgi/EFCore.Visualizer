namespace ExecutionPlanVisualizer.Tests
{
    [TestClass]
    public class ManagementStudioTests
    {
        private const string Application = @"C:\SSMS\Common7\IDE\SSMS.exe";
        private const string PlanFile = @"C:\Temp\plan.sqlplan";

        private static string[] Arguments(string connectionString, int version, string server = @"(localdb)\MSSQLLocalDB", string database = "Shop") =>
            ManagementStudio.CreateStartInfo(Application, PlanFile, server, database, connectionString, version).ArgumentList.ToArray();

        [TestMethod]
        public void OnlyManagementStudioIsManagementStudio()
        {
            Assert.IsTrue(ManagementStudio.Is(Application));
            Assert.IsTrue(ManagementStudio.Is(@"D:\Tools\ssms.exe"));
            Assert.IsFalse(ManagementStudio.Is(@"C:\Windows\notepad.exe"));
            Assert.IsFalse(ManagementStudio.Is(null));
        }

        [TestMethod]
        public void PlanFileServerAndDatabaseArePassed()
        {
            CollectionAssert.AreEqual(
                new[] { PlanFile, "-S", @"(localdb)\MSSQLLocalDB", "-d", "Shop", "-nosplash" },
                Arguments("Data Source=(localdb)\\MSSQLLocalDB;Initial Catalog=Shop;Integrated Security=SSPI", version: 21));
        }

        [TestMethod]
        public void WindowsAuthenticationNeedsASwitchBeforeVersion21()
        {
            const string connectionString = "Data Source=.;Initial Catalog=Shop;Integrated Security=True";

            CollectionAssert.Contains(Arguments(connectionString, version: 20), "-E");
            CollectionAssert.Contains(Arguments(connectionString, version: 18), "-E");
            CollectionAssert.DoesNotContain(Arguments(connectionString, version: 21), "-E");
        }

        [TestMethod]
        public void SqlLoginPassesTheUserAndNeverThePassword()
        {
            foreach (var userKeyword in new[] { "User ID", "UID", "User" })
            {
                var arguments = Arguments($"Data Source=.;Initial Catalog=Shop;{userKeyword}=reporting;Password=secret", version: 21);

                CollectionAssert.AreEqual(new[] { "-U", "reporting" }, arguments.SkipWhile(argument => argument != "-U").Take(2).ToArray(), userKeyword);
                Assert.IsFalse(arguments.Any(argument => argument.Contains("secret")), userKeyword);
                CollectionAssert.DoesNotContain(arguments, "-E");
            }
        }

        [TestMethod]
        public void EncryptionSettingsFollowTheConnectionString()
        {
            CollectionAssert.IsSubsetOf(new[] { "-N", "Optional" }, Arguments("Data Source=.;Encrypt=False", version: 21));
            CollectionAssert.IsSubsetOf(new[] { "-N", "Strict" }, Arguments("Data Source=.;Encrypt=Strict", version: 21));
            CollectionAssert.DoesNotContain(Arguments("Data Source=.;Encrypt=True", version: 21), "-N");

            CollectionAssert.Contains(Arguments("Data Source=.;TrustServerCertificate=True", version: 21), "-C");
            CollectionAssert.Contains(Arguments("Data Source=.;Trust Server Certificate=yes", version: 21), "-C");
            CollectionAssert.DoesNotContain(Arguments("Data Source=.", version: 21), "-C");
        }

        [TestMethod]
        public void VersionsBefore20DoNotKnowTheEncryptionSwitches()
        {
            var arguments = Arguments("Data Source=.;Encrypt=False;TrustServerCertificate=True", version: 19);

            CollectionAssert.DoesNotContain(arguments, "-N");
            CollectionAssert.DoesNotContain(arguments, "-C");
        }

        [TestMethod]
        public void ConnectionWithoutAServerOpensOnlyThePlan()
        {
            CollectionAssert.AreEqual(new[] { PlanFile, "-nosplash" }, Arguments("", version: 21, server: "", database: ""));
        }
    }
}
