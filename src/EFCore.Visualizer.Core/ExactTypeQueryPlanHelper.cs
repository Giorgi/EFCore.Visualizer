using System.Linq;
using System.Linq.Expressions;

namespace IQueryableObjectSource;

/// <summary>
/// The entry points of <see cref="QueryPlanHelper"/>, for a debugger that passes an argument only to a parameter of
/// exactly the argument's type. netcoredbg (the debugger of VS Code forks such as Cursor and VSCodium) is one: it
/// neither converts a query to <c>object</c> nor implements casts, so it can't call <c>QueryPlanHelper.GetPlanFile(query)</c>.
/// The caller closes this class over the runtime types of the query's provider and expression, which can always be
/// named, unlike the type of a query that projects into an anonymous type, and passes those two:
/// <c>IQueryableObjectSource.ExactTypeQueryPlanHelper&lt;EntityQueryProvider, MethodCallExpression2&gt;.GetPlanFile(query.Provider, query.Expression)</c>.
/// </summary>
public static class ExactTypeQueryPlanHelper<TProvider, TExpression>
    where TProvider : IQueryProvider
    where TExpression : Expression
{
    /// <inheritdoc cref="QueryPlanHelper.GetQueryFile"/>
    public static string GetQueryFile(TProvider provider, TExpression expression) => QueryPlanHelper.GetQueryFile(Rebuild(provider, expression));

    /// <inheritdoc cref="QueryPlanHelper.GetQueryString"/>
    public static string GetQueryString(TProvider provider, TExpression expression) => QueryPlanHelper.GetQueryString(Rebuild(provider, expression));

    /// <inheritdoc cref="QueryPlanHelper.GetPlanFile"/>
    public static string GetPlanFile(TProvider provider, TExpression expression) => QueryPlanHelper.GetPlanFile(Rebuild(provider, expression));

    // The same query: an EF Core query is its provider and expression. Creating it doesn't run it.
    private static IQueryable Rebuild(TProvider provider, TExpression expression) => provider.CreateQuery(expression);
}
