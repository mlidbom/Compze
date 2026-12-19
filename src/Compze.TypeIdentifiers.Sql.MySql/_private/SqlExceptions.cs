using MySqlConnector;

namespace Compze.TypeIdentifiers.Sql.MySql._private;

//We will most likely want to make higher level policy based on this information, so let's start concentrating it here rather than spreading it everywhere.
static class SqlExceptions
{
#pragma warning disable CA1724 // Type name intentionally matches namespace concept
   internal static class MySql
   {
      internal static bool IsCommandCancellation(MySqlException failure) => failure.ErrorCode == MySqlErrorCode.QueryInterrupted;
   }
}
