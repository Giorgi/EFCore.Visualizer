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
        private DbConnection connection;

        public PlanSession(QuerySource querySource) => this.querySource = querySource;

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

            // The connection belongs to the script's data context and outlives the command.
            connection = command.Connection;
            Features = DatabaseFeatures.For(command);

            var (rawPlan, pageFile) = QueryPlanHelper.GetPlan(command, () => Query = querySource.GetQueryString(command));
            RawPlan = rawPlan;

            return pageFile;
        }

        public async Task CreateIndexAsync(string script)
        {
            var needToClose = false;

            try
            {
                if (connection.State != ConnectionState.Open)
                {
                    needToClose = true;
                    await connection.OpenAsync();
                }

                await using var command = connection.CreateCommand();
                command.CommandText = script;
                await command.ExecuteNonQueryAsync();
            }
            finally
            {
                if (needToClose)
                {
                    connection.Close();
                }
            }
        }
    }
}
