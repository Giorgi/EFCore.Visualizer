using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Text.Encodings.Web;

namespace IQueryableObjectSource;

internal abstract class DatabaseProvider(DbCommand command)
{
    protected DbCommand Command { get; } = command;

    public string ExtractPlan()
    {
        var needToClose = false;

        try
        {
            if (Command.Connection.State != ConnectionState.Open)
            {
                needToClose = true;
                Command.Connection.Open();
            }

            var stopwatch = Stopwatch.StartNew();
            try
            {
                return ExtractPlanInternal(Command);
            }
            catch (Exception ex) when (IsCommandTimeout(ex, stopwatch.Elapsed))
            {
                var seconds = Command.CommandTimeout == 1 ? "1 second" : $"{Command.CommandTimeout} seconds";
                throw new TimeoutException($"The query took longer than the database command timeout ({seconds}). " +
                    "Getting the plan runs the query, so raise the timeout, for example with Database.SetCommandTimeout on the DbContext, and try again.", ex);
            }
        }
        finally
        {
            if (needToClose)
            {
                Command.Connection.Close();
            }
        }
    }

    /// <summary>
    /// Whether the plan query failed because of the command timeout. Providers report it differently (Npgsql's
    /// TimeoutException is an inner exception, SqlClient has none), so a failure after the timeout has passed counts too.
    /// </summary>
    private bool IsCommandTimeout(Exception exception, TimeSpan elapsed)
    {
        if (Command.CommandTimeout <= 0)
        {
            return false;
        }

        if (elapsed >= TimeSpan.FromSeconds(Command.CommandTimeout))
        {
            return true;
        }

        for (var e = exception; e != null; e = e.InnerException)
        {
            if (e is TimeoutException)
            {
                return true;
            }
        }

        return false;
    }

    protected abstract string ExtractPlanInternal(DbCommand command);

    internal abstract string GetPlanDirectory(string baseDirectory);

    /// <summary>
    /// Encodes <paramref name="input"/> for a JavaScript string literal in a template's inline script.
    /// The query and plan can contain data (parameter values, literals), so this also escapes
    /// &lt; (a "&lt;/script&gt;" would end the script), quotes, ` and &amp; as \uXXXX.
    /// </summary>
    public virtual string Encode(string input) => JavaScriptEncoder.Default.Encode(input);
}