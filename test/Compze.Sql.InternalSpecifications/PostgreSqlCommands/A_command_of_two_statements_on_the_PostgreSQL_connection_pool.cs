using Compze.Contracts;
using Compze.Contracts.Exceptions;
using Compze.Sql.Common._internal;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Common.Commands;
using Compze.Sql.PostgreSql.Connections;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Sql.InternalSpecifications.PostgreSqlCommands;

///<summary>A command of two statements on a connection from Compze's PostgreSQL connection pool. Npgsql sends a command's statements after<br/>
/// the first from the thread pool, so run synchronously it would wait for a free pool thread, and stall while the pool is busy.</summary>
public class A_command_of_two_statements_on_the_PostgreSQL_connection_pool : UniversalTestBase
{
   const string TwoStatements = "SELECT 1; SELECT 2";

   DomainDatabaseOnTheCurrentSqlLayer? _database;

   ///<summary>The pool of a PostgreSQL domain database: skips the specification on the other sql layers, whose providers send a command's<br/>
   /// statements on the calling thread.</summary>
   IPgSqlConnectionPool ThePool()
   {
      if(TestEnv.SqlLayer != SqlLayer.PgSql) Assert.Skip("Only PostgreSQL's provider sends a command's later statements from the thread pool.");
      _database ??= DomainDatabaseOnTheCurrentSqlLayer.Named("TwoStatementsDatabase");
      return _database.Container.Resolve<IPgSqlConnectionPool>();
   }

   protected override async Task DisposeAsyncInternal()
   {
      if(_database != null) await _database.DisposeAsync();
   }

   [PCT] public void run_synchronously_fails_at_once_naming_the_command()
   {
      var pool = ThePool();
      Invoking(() => pool.UseCommand(command => command.SetCommandText(TwoStatements).ExecuteNonQuery()))
        .Must().Throw<StateAssertionFailedException>()
        .Which.Message.Must().Contain(TwoStatements);
   }

   [PCT] public async Task run_asynchronously_returns_the_first_statements_result() =>
      Convert.ToInt32(await ThePool().UseCommandAsync(async command => await command.SetCommandText(TwoStatements).ExecuteScalarAsync()), System.Globalization.CultureInfo.InvariantCulture).Must().Be(1);
}
