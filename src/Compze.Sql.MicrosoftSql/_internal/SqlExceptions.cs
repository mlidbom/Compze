using System.Globalization;
using System.Resources;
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

      static readonly ResourceManager SqlClientResources = new("Microsoft.Data.SqlClient.Resources.Strings", typeof(SqlCommand).Assembly);

      ///<summary>SqlClient can report cancellation before sending a command as a plain <see cref="InvalidOperationException"/>.<br/>
      /// Its own localized cancellation message identifies that failure across throw sites and JIT inlining.</summary>
      internal static bool IsCommandCancellation(InvalidOperationException failure)
      {
         //hack: SqlClient's SQL.OperationCancelled uses the internal SQL_OperationCancelled resource. See dev_docs/hacks-and-fragile-ways.md.
         if(failure.GetType() != typeof(InvalidOperationException) || failure.TargetSite?.DeclaringType?.Assembly != typeof(SqlCommand).Assembly)
            return false;

         if(MatchesCancellationMessage(CultureInfo.InvariantCulture)) return true;

         //The throwing thread may have used another UI culture. Its translated message came from an already loaded SqlClient satellite.
         return AppDomain.CurrentDomain.GetAssemblies()
                         .Select(it => it.GetName())
                         .Any(it => it is { Name: "Microsoft.Data.SqlClient.resources", CultureInfo: {} culture } && MatchesCancellationMessage(culture));

         bool MatchesCancellationMessage(CultureInfo culture) => failure.Message == SqlClientResources.GetString("SQL_OperationCancelled", culture);
      }

      public static bool IsPrimaryKeyViolation(SqlException e) => e.Number == PrimaryKeyViolationSqlErrorNumber;
   }
}
