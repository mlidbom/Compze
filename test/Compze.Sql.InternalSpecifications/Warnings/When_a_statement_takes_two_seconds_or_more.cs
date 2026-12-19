using System.Diagnostics;
using Compze.Internals.Logging;
using Compze.Must;
using Compze.Threading.ResourceAccess;
using Compze.Sql.InternalSpecifications.TestInfrastructure;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Sql.InternalSpecifications.Warnings;

///<summary>A statement that keeps its database server busy for longer than two seconds, run through a sql layer's connection pool, with<br/>
/// <see cref="CompzeLogger.Backend"/> recording every warning in the process for this class, and passing each line on to the backend it had.</summary>
public class When_a_statement_takes_two_seconds_or_more : IAsyncDisposable
{
   ///<summary>Every warning logged in this process from the first such case on: the cases of the other sql layers run beside this one, and<br/>
   /// each finds its own warning by its statement's mark.</summary>
   static readonly IThreadShared<List<string>> WarningsLogged = IThreadShared.New(new List<string>());

   static When_a_statement_takes_two_seconds_or_more() => CompzeLogger.Backend = new RecordingTheWarnings(CompzeLogger.Backend);

   readonly string _mark = $"slow-statement-{Guid.NewGuid():N}";
   readonly DomainDatabaseOnTheCurrentSqlLayer _database = DomainDatabaseOnTheCurrentSqlLayer.Named("SlowStatementDatabase");

   public When_a_statement_takes_two_seconds_or_more() =>
      _database.ExecuteNonQuery($"/* {_mark} */ " + EachSqlLayerTheoryAttribute.SqlLayer switch
      {
         SqlLayer.MsSql => "WAITFOR DELAY '00:00:02.2'",
         SqlLayer.MySql => "DO SLEEP(2.2)",
         SqlLayer.PgSql => "SELECT pg_sleep(2.2)",
         _              => throw new UnreachableException($"{EachSqlLayerTheoryAttribute.SqlLayer} is not a {nameof(SqlLayer)}.")
      });

   public ValueTask DisposeAsync() => _database.DisposeAsync();

   string? TheWarningAboutThisStatement() => WarningsLogged.Locked(it => it.SingleOrDefault(warning => warning.Contains(_mark, StringComparison.Ordinal)));

   [EachSqlLayerTheory] public void a_warning_says_how_long_the_statement_took_and_names_it() =>
      TheWarningAboutThisStatement().Must().Satisfy(it => it != null && it.StartsWith("A SQL statement took", StringComparison.Ordinal));

   ///<summary>Records each warning in <see cref="WarningsLogged"/>, and writes every line to <paramref name="previous"/> as well.</summary>
   sealed class RecordingTheWarnings(ILogBackend previous) : ILogBackend
   {
      readonly ILogBackend _previous = previous;

      public void Write(LogLine line)
      {
         if(line.Level == LogLevel.Warning) WarningsLogged.Locked(it => it.Add(line.RenderedMessage()));
         _previous.Write(line);
      }
   }
}
