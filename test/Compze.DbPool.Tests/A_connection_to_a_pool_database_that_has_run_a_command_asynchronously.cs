using System.Data.Common;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Tests;

///<summary>A connection of the database provider's own, to a database of the pool, which has opened and run a command asynchronously:<br/>
/// what Compze's asynchronous paths do with a connection that its synchronous paths may get from the provider's pool next. It is a<br/>
/// physical connection of its own, outside the provider's pool, so that nothing but this has used it.</summary>
///<remarks>On Linux, a socket used asynchronously is non-blocking from then on, and .NET emulates a synchronous call on it. Whether that<br/>
/// call then needs a thread-pool thread decides whether every synchronous database call of a process that also calls asynchronously<br/>
/// stalls under load, on Linux. A single call rarely shows it: two hundred one after the other do.</remarks>
public class A_connection_to_a_pool_database_that_has_run_a_command_asynchronously : DbPoolTestBase
{
   const int SynchronousCommands = 200;

   DbConnection? _connection;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) return;
      _connection = CreateConnectionOutsideTheProvidersPool("a connection that has run a command asynchronously");
      await _connection.OpenAsync(TestContext.Current.CancellationToken);
      await using var command = _connection.CreateCommand();
      command.CommandText = "select 'asynchronously'";
      await command.ExecuteScalarAsync(TestContext.Current.CancellationToken);
   }

   protected override void DisposeInternal()
   {
      _connection?.Dispose();
      base.DisposeInternal();
   }

   [Collection(nameof(NonParallelCollection))]
   public class while_every_thread_pool_thread_is_held : A_connection_to_a_pool_database_that_has_run_a_command_asynchronously
   {
      [PCT] public void it_runs_two_hundred_synchronous_commands_one_after_the_other()
      {
         if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) Assert.Skip("SQLite has no socket.");
         EveryThreadPoolThreadHeld.Run(() => ResultsOfSynchronousCommandsOneAfterTheOther(_connection!, SynchronousCommands))
                                  .Must().Satisfy(results => results.Count == SynchronousCommands && results.All(it => "synchronously".Equals(it)));
      }
   }
}
