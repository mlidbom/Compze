using Compze.TypeIdentifiers.Sql.Common._internal;
using Compze.SystemBX;
using Npgsql;

namespace Compze.TypeIdentifiers.Sql.PostgreSql._internal;

//We will most likely want to make higher level policy based on this information, so let's start concentrating it here rather than spreading it everywhere.
static class SqlExceptions
{
   internal static class PgSql
   {
      const int PrimaryKeyViolationSqlErrorNumber = 23505;
      public static bool IsPrimaryKeyViolation(PostgresException e) => e.SqlState == PrimaryKeyViolationSqlErrorNumber.ToStringInvariant();

      ///<summary>Whether <paramref name="failure"/>, or a failure it wraps, says PostgreSQL rolled its transaction back as the victim of a<br/>
      /// deadlock, SQLSTATE 40P01 (<see cref="PostgresErrorCodes.DeadlockDetected"/>): the same work, run again in a new transaction, can succeed.</summary>
      internal static bool IsDeadlockVictim(Exception failure) =>
         DriverFailures.In<PostgresException>(failure).Any(it => it.SqlState == PostgresErrorCodes.DeadlockDetected);
   }
}