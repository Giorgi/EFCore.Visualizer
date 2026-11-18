using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using ExecutionPlanVisualizer.Helpers;

namespace ExecutionPlanVisualizer
{
    /// <summary>
    /// What the control offers beyond the plan page, which depends on the database: the file type a plan is saved
    /// as, the website it can be shared on, and its missing indexes.
    /// </summary>
    internal class DatabaseFeatures
    {
        /// <summary>Chosen by the command's type name, as EFCore.Visualizer.Core chooses its provider.</summary>
        public static DatabaseFeatures For(DbCommand command)
        {
            return command.GetType().FullName switch
            {
                "Microsoft.Data.SqlClient.SqlCommand" => new SqlServerFeatures(),
                "System.Data.SqlClient.SqlCommand" => new SqlServerFeatures(),
                "Npgsql.NpgsqlCommand" => new PostgresFeatures(),
                // Its plan is the HTML tree that the page shows.
                "Microsoft.Data.Sqlite.SqliteCommand" => new DatabaseFeatures { PlanExtension = "html", PlanSaveDialogFilter = "HTML Files|*.html" },
                _ => new DatabaseFeatures()
            };
        }

        public string PlanExtension { get; protected set; } = "txt";
        public string PlanSaveDialogFilter { get; protected set; } = "Text Files|*.txt";

        /// <summary>Null when there is no website to share this database's plans on.</summary>
        public virtual string SharePlanWebsite => null;

        /// <summary>Uploads the plan and returns its link.</summary>
        public virtual Task<string> SharePlanAsync(string plan, string query) => throw new NotSupportedException();

        public virtual List<MissingIndexDetails> GetMissingIndexes(string rawPlan) => new List<MissingIndexDetails>();
    }

    internal sealed class PostgresFeatures : DatabaseFeatures
    {
        public override string SharePlanWebsite => "https://explain.dalibo.com/";

        public override async Task<string> SharePlanAsync(string plan, string query)
        {
            using var client = new HttpClient();
            var data = new { plan, title = "Query Plan from LINQPad", query };
            var response = await client.PostAsJsonAsync("https://explain.dalibo.com/new.json", data);
            response.EnsureSuccessStatusCode();

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
            var planId = document.RootElement.GetProperty("id").GetString();

            return $"https://explain.dalibo.com/plan/{planId}";
        }
    }

    internal sealed class SqlServerFeatures : DatabaseFeatures
    {
        private static readonly XNamespace PlanXmlNamespace = "http://schemas.microsoft.com/sqlserver/2004/07/showplan";

        public SqlServerFeatures()
        {
            PlanExtension = "sqlplan";
            PlanSaveDialogFilter = "Execution Plan Files|*.sqlplan";
        }

        public override string SharePlanWebsite => "https://www.brentozar.com/pastetheplan/";

        public override async Task<string> SharePlanAsync(string plan, string query)
        {
            // The address the website's own page posts to (its pastetheplan.min.js), with the same request.
            using var client = new HttpClient();
            var response = await client.PostAsJsonAsync("https://i7is2wx2pd.execute-api.us-west-2.amazonaws.com/id", new { queryplan_xml = plan });
            response.EnsureSuccessStatusCode();

            using var document = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());

            // A plan the website doesn't take, such as one over its size limit, comes back as an error with a message.
            if (document.RootElement.TryGetProperty("error", out _))
            {
                var message = document.RootElement.TryGetProperty("message", out var text) ? text.GetString() : "The website didn't accept the plan.";
                throw new InvalidOperationException(message);
            }

            var planId = document.RootElement.GetProperty("id").GetString();

            return $"https://www.brentozar.com/pastetheplan/?id={planId}";
        }

        public override List<MissingIndexDetails> GetMissingIndexes(string rawPlan)
        {
            var document = XDocument.Parse(rawPlan);

            var missingIndexGroups = document.Descendants(PlanXmlNamespace.WithName("MissingIndexGroup"));

            var result = from missingIndexGroup in missingIndexGroups

                         let missingIndexes = missingIndexGroup.Descendants(PlanXmlNamespace.WithName("MissingIndex"))

                         let indexes = from missingIndex in missingIndexes
                                       let columnGroups = missingIndex.Descendants(PlanXmlNamespace.WithName("ColumnGroup"))

                                       let equalityColumns = (from columnGroup in columnGroups
                                                              where columnGroup.AttributeValue("Usage") == "EQUALITY"
                                                              from column in columnGroup.Descendants()
                                                              select column.AttributeValue("Name"))

                                       let inequalityColumns = (from columnGroup in columnGroups
                                                                where columnGroup.AttributeValue("Usage") == "INEQUALITY"
                                                                from column in columnGroup.Descendants()
                                                                select column.AttributeValue("Name"))

                                       let includeColumns = (from columnGroup in columnGroups
                                                             where columnGroup.AttributeValue("Usage") == "INCLUDE"
                                                             from column in columnGroup.Descendants()
                                                             select column.AttributeValue("Name"))

                                       select new MissingIndexDetails
                                       {
                                           Impact = Convert.ToDouble(missingIndexGroup.AttributeValue("Impact"), System.Globalization.CultureInfo.InvariantCulture),

                                           Database = missingIndex.AttributeValue("Database"),
                                           Table = missingIndex.AttributeValue("Table"),
                                           Schema = missingIndex.AttributeValue("Schema"),

                                           EqualityColumns = new List<string>(equalityColumns),
                                           InequalityColumns = new List<string>(inequalityColumns),

                                           IncludeColumns = new List<string>(includeColumns)
                                       }

                         from index in indexes
                         select index;

            return result.ToList();
        }
    }
}
