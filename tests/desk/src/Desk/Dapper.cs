using System.Data;

// Stands in for the Dapper package, which runs SQL text.
namespace Dapper;

public static class SqlMapper
{
    public static int Execute(this IDbConnection connection, string sql) => connection.State == ConnectionState.Open ? sql.Length : 0;
}
