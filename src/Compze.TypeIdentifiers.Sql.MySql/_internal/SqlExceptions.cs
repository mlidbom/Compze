using Compze.TypeIdentifiers.Sql.Common._internal;
using MySqlConnector;

namespace Compze.TypeIdentifiers.Sql.MySql._internal;

//We will most likely want to make higher level policy based on this information, so let's start concentrating it here rather than spreading it everywhere.
static class SqlExceptions
{
#pragma warning disable CA1724 // Type name intentionally matches namespace concept
   internal static class MySql
   {
      internal static bool IsCommandCancellation(MySqlException failure) => failure.ErrorCode == MySqlErrorCode.QueryInterrupted;

      public static bool IsPrimaryKeyViolation(MySqlException e) => e.ErrorCode == MySqlErrorCode.DuplicateKeyEntry;

      ///<summary>Whether <paramref name="failure"/>, or a failure it wraps, says MySQL rolled its transaction back as the victim of a<br/>
      /// deadlock, error 1213 (<see cref="MySqlErrorCode.LockDeadlock"/>): the same work, run again in a new transaction, can succeed.</summary>
      internal static bool IsDeadlockVictim(Exception failure) =>
         DriverFailures.In<MySqlException>(failure).Any(it => it.ErrorCode == MySqlErrorCode.LockDeadlock);
   }
}
