using Compze.Internals.Sql.Common._internal;
using MySqlConnector;

namespace Compze.Internals.Sql.MySql.Commands;

//We will most likely want to make higher level policy based on this information, so let's start concentrating it here rather than spreading it everywhere.
public static class SqlExceptions
{
#pragma warning disable CA1724 // Type name intentionally matches namespace concept
   public static class MySql
   {
      internal static bool IsCommandCancellation(MySqlException failure) => failure.ErrorCode == MySqlErrorCode.QueryInterrupted;

      public static bool IsPrimaryKeyViolation(MySqlException e) => e.ErrorCode == MySqlErrorCode.DuplicateKeyEntry;

      ///<summary>Whether <paramref name="failure"/>, or a failure it wraps, says MySQL rolled its transaction back as the victim of a<br/>
      /// deadlock, error 1213 (<see cref="MySqlErrorCode.LockDeadlock"/>): the same work, run again in a new transaction, can succeed.</summary>
      public static bool IsDeadlockVictim(Exception failure) =>
         DriverFailures.In<MySqlException>(failure).Any(it => it.ErrorCode == MySqlErrorCode.LockDeadlock);
   }
}
