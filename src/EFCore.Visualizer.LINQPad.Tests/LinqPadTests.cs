using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ExecutionPlanVisualizer.Tests
{
    /// <summary>
    /// The package in LINQPad itself: LPRun, LINQPad's command line, runs scripts that reference the built DLL and
    /// call DumpPlan.
    ///
    /// A test is inconclusive without its version of LINQPad, and the LINQ to SQL test without SQL Server LocalDB.
    /// The LINQPAD_REQUIRED environment variable lists the versions that must be there ("9", or "8,9"): for them
    /// the tests fail instead. The CI workflow sets it, after it installs LINQPad.
    /// </summary>
    [TestClass]
    public class LinqPadTests
    {
        private const string LocalDb = @"(localdb)\MSSQLLocalDB";
        private const string Database = "EFCoreVisualizerLINQPadTests";

        private static readonly string OutputFolder = AppContext.BaseDirectory;

        [TestMethod]
        [DataRow(9)]
        [DataRow(8)]
        public void DumpPlanShowsThePlanOfAnEntityFrameworkCoreQuery(int version)
        {
            var lprun = FindLPRun(version);
            var databaseFile = Path.Combine(Path.GetTempPath(), $"EFCore.Visualizer.LINQPad.Tests-{Guid.NewGuid():N}.db");

            try
            {
                // What a real script gets from NuGet, as files of this test's output folder.
                var script = ReadScript("EntityFrameworkCoreScript.linq", "Microsoft.EntityFrameworkCore", "Microsoft.Data.Sqlite", "SQLitePCLRaw", "Microsoft.Extensions.")
                    .Replace("{DatabaseFile}", databaseFile);

                var output = Run(lprun, script);

                // The script's own checks of each step of DumpPlan, and then the panel that DumpPlan dumped. LPRun
                // has no panels: it prints the control as an object, under the panel's title.
                StringAssert.Contains(output, "source=EFCoreQuerySource", output);
                StringAssert.Contains(output, "plan names the index=True", output);
                StringAssert.Contains(output, "templates linked=True", output);
                StringAssert.Contains(output, "browser started=True", output);
                StringAssert.Contains(output, "Query Execution Plan", output);
                Assert.IsFalse(output.Contains("FAILED"), output);
            }
            finally
            {
                File.Delete(databaseFile);
            }
        }

        /// <summary>
        /// LINQ to SQL is the driver of LINQPad's own SQL Server connections, and exists only inside LINQPad. The
        /// script has such a connection, to a database that this test makes in LocalDB.
        /// </summary>
        [TestMethod]
        [DataRow(9)]
        [DataRow(8)]
        public void DumpPlanShowsThePlanOfALinqToSqlQuery(int version)
        {
            var lprun = FindLPRun(version);

            CreateDatabase(lprun, version);

            try
            {
                var output = Run(lprun, ReadScript("LinqToSqlScript.linq").Replace("{Server}", LocalDb).Replace("{Database}", Database));

                StringAssert.Contains(output, "source=LinqToSqlQuerySource", output);
                StringAssert.Contains(output, "features=SqlServerFeatures", output);
                StringAssert.Contains(output, "plan is a SQL Server plan=True", output);
                StringAssert.Contains(output, "query names the table=True", output);
                StringAssert.Contains(output, "connection=Closed", output);

                // A LINQ to SQL script has no Entity Framework Core, and the package must not ask for it.
                StringAssert.Contains(output, "Entity Framework Core loaded=False", output);
                StringAssert.Contains(output, "Query Execution Plan", output);
                Assert.IsFalse(output.Contains("FAILED"), output);
            }
            finally
            {
                Run(lprun, SqlScript("master", DropDatabaseSql));
            }
        }

        private const string DropDatabaseSql = $"IF DB_ID('{Database}') IS NOT NULL BEGIN ALTER DATABASE [{Database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{Database}]; END";

        private static void CreateDatabase(string lprun, int version)
        {
            var output = Run(lprun, SqlScript("master", DropDatabaseSql + $"; CREATE DATABASE [{Database}]; SELECT 'database ' + 'created'"));

            if (!output.Contains("database created"))
            {
                Unavailable(version, $"SQL Server LocalDB is not available: {output}");
            }

            Run(lprun, SqlScript(Database, "CREATE TABLE Orders (OrderId int IDENTITY PRIMARY KEY, CustomerId int NOT NULL, Status varchar(20) NOT NULL); INSERT Orders (CustomerId, Status) VALUES (3, 'paid'), (4, 'new')"));
        }

        /// <summary>A script in LINQPad's SQL language, with a connection to <paramref name="database"/> in LocalDB.</summary>
        private static string SqlScript(string database, string sql) => $"""
            <Query Kind="SQL">
              <Connection>
                <ID>5f0f8c38-6b1f-4f0e-9d59-6f0a1d6b7c01</ID>
                <Persist>false</Persist>
                <Server>{LocalDb}</Server>
                <Database>{database}</Database>
              </Connection>
            </Query>

            {sql}
            """;

        /// <summary>
        /// LPRun of LINQPad <paramref name="version"/>: in LINQPad's own folder, or on the PATH, where a package
        /// manager puts it.
        /// </summary>
        private static string FindLPRun(int version)
        {
            var name = $"LPRun{version}.exe";

            var folders = new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), $"LINQPad{version}") }
                .Concat((Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries));

            var lprun = folders.Select(folder => Path.Combine(folder, name)).FirstOrDefault(File.Exists);

            if (lprun == null)
            {
                Unavailable(version, $"LINQPad {version} is not installed: no {name} in its folder under Program Files or on the PATH.");
            }

            return lprun;
        }

        /// <summary>Fails the test for a version of LINQPad that must be there, and makes it inconclusive for any other.</summary>
        private static void Unavailable(int version, string message)
        {
            var required = (Environment.GetEnvironmentVariable("LINQPAD_REQUIRED") ?? "").Split(',', StringSplitOptions.TrimEntries);

            if (required.Contains(version.ToString()))
            {
                Assert.Fail(message);
            }

            Assert.Inconclusive(message);
        }

        /// <summary>
        /// A script of this project, with references to the package's DLL, to WebView2, and to the DLLs of the
        /// output folder whose names start with one of <paramref name="otherReferences"/>.
        /// </summary>
        private static string ReadScript(string fileName, params string[] otherReferences)
        {
            string[] prefixes = ["LINQPadQueryPlanVisualizer.", "Microsoft.Web.WebView2.", .. otherReferences];

            var references = Directory.GetFiles(OutputFolder, "*.dll")
                .Where(file => prefixes.Any(prefix => Path.GetFileName(file).StartsWith(prefix, StringComparison.Ordinal)))
                .Select(file => $"  <Reference>{file}</Reference>");

            return File.ReadAllText(Path.Combine(OutputFolder, fileName)).Replace("  <!-- References -->", string.Join(Environment.NewLine, references));
        }

        /// <summary>Runs <paramref name="script"/> and returns everything it printed.</summary>
        private static string Run(string lprun, string script)
        {
            var scriptFile = Path.Combine(Path.GetTempPath(), $"EFCore.Visualizer.LINQPad.Tests-{Guid.NewGuid():N}.linq");
            File.WriteAllText(scriptFile, script);

            try
            {
                var startInfo = new ProcessStartInfo(lprun) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
                startInfo.ArgumentList.Add(scriptFile);

                // SQLite's native library is in the output folder's runtimes folder. A script that references the
                // managed DLLs by path finds it on the PATH.
                var native = Path.Combine(OutputFolder, "runtimes", $"win-{RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant()}", "native");
                startInfo.Environment["PATH"] = native + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH");

                using var process = Process.Start(startInfo)!;

                var error = process.StandardError.ReadToEndAsync();
                var output = process.StandardOutput.ReadToEndAsync();

                if (!process.WaitForExit(TimeSpan.FromMinutes(3)))
                {
                    process.Kill(entireProcessTree: true);
                    Assert.Fail("LPRun did not finish in 3 minutes.");
                }

                return output.Result + error.Result;
            }
            finally
            {
                File.Delete(scriptFile);
            }
        }
    }
}
