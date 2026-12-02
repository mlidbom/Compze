using Microsoft.Data.SqlClient;

namespace Compze.Sql.MicrosoftSql._internal;

//We will most likely want to make higher level policy based on this information, so let's start concentrating it here rather than spreading it everywhere.
static class SqlExceptions
{
   internal static class MsSql
   {
      const int PrimaryKeyViolationSqlErrorNumber = 2627;
      ///<summary>SqlClient reports an interrupted command with error number and state zero, at its minimum error class (11).
      /// It can also report 3621 (statement terminated) or 3980 (batch aborted). Neither server error alone identifies cancellation.</summary>
      internal static bool IsCommandCancellation(SqlException failure) =>
         failure.Errors.Cast<SqlError>().Any(it => it is { Number: 0, State: 0, Class: 11 })
         && failure.Errors.Cast<SqlError>().All(it => it is { Number: 0, State: 0, Class: 11 } or { Number: 3621 or 3980 });

      ///<summary>SqlClient 6.1.3's TdsParserStateObject.ExecuteFlush, reached through SqlCommand.InternalExecuteNonQueryAsync,<br/>
      /// throws an <see cref="InvalidOperationException"/> itself if cancelled before sending the first packet. Identify that throw site<br/>
      /// independently of the driver's localized message. Observed in CI run 46845324694, job 143336191999.</summary>
      internal static bool IsCancellationBeforeFlushingTheFirstPacket(InvalidOperationException failure)
      {
         //hack: Depends on SqlClient's internal TdsParserStateObject.ExecuteFlush. If an upgrade changes the throw site,
         //   When_SqlClient_is_writing_a_command_that_has_not_been_sent fails. See dev_docs/hacks-and-fragile-ways.md.
         return failure.GetType() == typeof(InvalidOperationException)
             && failure.TargetSite is { Name: "ExecuteFlush", DeclaringType: {} type }
             && type.Assembly == typeof(SqlCommand).Assembly
             && type.FullName == "Microsoft.Data.SqlClient.TdsParserStateObject";
      }

      public static bool IsPrimaryKeyViolation(SqlException e) => e.Number == PrimaryKeyViolationSqlErrorNumber;
   }
}
