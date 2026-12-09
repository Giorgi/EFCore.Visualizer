using System.Data.Common;

namespace IQueryableObjectSource;

public static partial class QueryPlanHelper
{
    private static partial DatabaseProvider GetAdditionalDatabaseProvider(DbCommand command) => null;
}
