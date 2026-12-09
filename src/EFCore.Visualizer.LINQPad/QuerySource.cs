using System;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using LINQPad;
using Microsoft.EntityFrameworkCore;

namespace ExecutionPlanVisualizer
{
    /// <summary>
    /// Makes the database command of a query, once for each time its plan is read. The command belongs to the
    /// caller, who disposes it.
    /// </summary>
    internal abstract class QuerySource
    {
        /// <summary>Returns null for a query that is neither Entity Framework Core nor LINQ to SQL.</summary>
        public static QuerySource Create(IQueryable queryable)
        {
            // Entity Framework Core is recognised by name. A LINQ to SQL script doesn't have its assemblies, and
            // naming one of its types here would fail to load there. The EF Core calls are all in EFCoreQuerySource.
            if (queryable.Provider.GetType().GetInterfaces().Any(type => type.FullName == "Microsoft.EntityFrameworkCore.Query.IAsyncQueryProvider"))
            {
                return CreateEFCoreQuerySource(queryable);
            }

            return LinqToSqlQuerySource.Create(queryable);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static QuerySource CreateEFCoreQuerySource(IQueryable queryable) => new EFCoreQuerySource(queryable);

        public abstract DbCommand CreateCommand();

        /// <summary>The SQL to show next to the plan.</summary>
        public abstract string GetQueryString(DbCommand command);
    }

    internal sealed class EFCoreQuerySource : QuerySource
    {
        private readonly IQueryable queryable;

        public EFCoreQuerySource(IQueryable queryable) => this.queryable = queryable;

        public override DbCommand CreateCommand() => queryable.CreateDbCommand();

        public override string GetQueryString(DbCommand command) => queryable.ToQueryString();
    }

    /// <summary>
    /// LINQ to SQL, the driver of LINQPad's own SQL Server connections. Its types are found by reflection: LINQPad
    /// ships its own build of the library, which no package could reference.
    /// </summary>
    internal sealed class LinqToSqlQuerySource : QuerySource
    {
        private readonly IQueryable queryable;
        private readonly object dataContext;
        private readonly MethodInfo getCommand;

        private LinqToSqlQuerySource(IQueryable queryable, object dataContext, MethodInfo getCommand)
        {
            this.queryable = queryable;
            this.dataContext = dataContext;
            this.getCommand = getCommand;
        }

        public new static QuerySource Create(IQueryable queryable)
        {
            if (!queryable.GetType().FullName.StartsWith("System.Data.Linq.", StringComparison.Ordinal))
            {
                return null;
            }

            // The query's own context, which isn't always the script's: a script can make more contexts.
            var contextField = queryable.GetType().GetField("context", BindingFlags.Instance | BindingFlags.NonPublic);
            var dataContext = contextField?.GetValue(queryable) ?? Util.CurrentDataContext;

            var getCommand = dataContext?.GetType().GetMethod("GetCommand", BindingFlags.Public | BindingFlags.Instance, null, new[] { typeof(IQueryable) }, null);

            return getCommand == null ? null : new LinqToSqlQuerySource(queryable, dataContext, getCommand);
        }

        public override DbCommand CreateCommand() => (DbCommand)getCommand.Invoke(dataContext, new object[] { queryable });

        public override string GetQueryString(DbCommand command) => command.CommandText;
    }
}
