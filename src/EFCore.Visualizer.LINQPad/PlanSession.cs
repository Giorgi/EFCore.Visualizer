using System.Data;
using System.Data.Common;
using System.Threading.Tasks;
using IQueryableObjectSource;

namespace ExecutionPlanVisualizer
{
    /// <summary>
    /// One query whose plan the control shows. The control reads the plan again after it creates an index.
    /// </summary>
    internal sealed class PlanSession
    {
        private readonly QuerySource querySource;

        public PlanSession(QuerySource querySource) => this.querySource = querySource;

        /// <summary>The query's connection, as of the last <see cref="ReadPlan"/>. It belongs to the script's data context.</summary>
        public DbConnection Connection { get; private set; }

        public DatabaseFeatures Features { get; private set; }

        /// <summary>The SQL of the query, as of the last <see cref="ReadPlan"/>.</summary>
        public string Query { get; private set; }

        /// <summary>The plan itself, as of the last <see cref="ReadPlan"/>: what is saved, shared and searched for missing indexes.</summary>
        public string RawPlan { get; private set; }

        /// <summary>
        /// Runs the plan query, which for most databases runs the query itself, and returns the path of the plan's
        /// page: a new file in the temp folder, which the caller deletes.
        /// </summary>
        public string ReadPlan()
        {
            using var command = querySource.CreateCommand();

            // The connection outlives the command.
            Connection = command.Connection;
            var (rawPlan, pageFile, database) = QueryPlanHelper.GetPlan(command, () => Query = querySource.GetQueryString(command));
            RawPlan = rawPlan;
            Features = DatabaseFeatures.For(database);

            return pageFile;
        }

        public async Task CreateIndexAsync(string script)
        {
            var needToClose = false;

            try
            {
                if (Connection.State != ConnectionState.Open)
                {
                    needToClose = true;
                    await Connection.OpenAsync();
                }

                await using var command = Connection.CreateCommand();
                command.CommandText = script;
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                if (needToClose)
                {
                    Connection.Close();
                }
            }
        }
    }
}
