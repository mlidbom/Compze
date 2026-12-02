using Microsoft.Data.SqlClient;

namespace Compze.Sql.MicrosoftSql._internal;

//We will most likely want to make higher level policy based on this information, so let's start concentrating it here rather than spreading it everywhere.
static class SqlExceptions
{
   internal static class MsSql
   {
      const int PrimaryKeyViolationSqlErrorNumber = 2627;
      ///<summary>SqlClient reports an interrupted command with error number and state zero, at its minimum error class (11).
      /// It can repeat those codes and add error 3621 (statement terminated). Other server errors and timeouts propagate.</summary>
      internal static bool IsCommandCancellation(SqlException failure) =>
         failure.Errors.Cast<SqlError>().Any(it => it is { Number: 0, State: 0, Class: 11 })
         && failure.Errors.Cast<SqlError>().All(it => it is { Number: 0, State: 0, Class: 11 } or { Number: 3621 });

      public static bool IsPrimaryKeyViolation(SqlException e) => e.Number == PrimaryKeyViolationSqlErrorNumber;
   }
}
