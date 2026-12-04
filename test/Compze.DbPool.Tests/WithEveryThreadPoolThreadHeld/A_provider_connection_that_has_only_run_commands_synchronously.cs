using System.Data.Common;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Tests.WithEveryThreadPoolThreadHeld;

///<summary>A connection of the database provider's own, to a database of the pool, which has opened and run a command synchronously only:<br/>
/// what a synchronous path would get from a pool of synchronous callers' own. A physical connection of its own, outside the provider's<br/>
/// pool, as <see cref="A_provider_connection_that_has_run_a_command_asynchronously"/>'s is.</summary>
///<remarks>On Linux, Npgsql leaves a PostgreSQL connection's socket non-blocking from its connect on, so .NET emulates its synchronous<br/>
/// calls as it does those of a socket used asynchronously: <see cref="TheLinuxSocketRace"/>. So PostgreSQL is skipped on Linux.</remarks>
[Collection(nameof(NonParallelCollection))]
public class A_provider_connection_that_has_only_run_commands_synchronously : DbPoolTestBase
{
   const int SynchronousCommands = 200;

   readonly DbConnection? _connection;

   public A_provider_connection_that_has_only_run_commands_synchronously()
   {
      if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) return;
      _connection = CreateConnectionOutsideTheProvidersPool("a connection that has only run commands synchronously");
      _connection.Open();
      ResultsOfSynchronousCommandsOneAfterTheOther(_connection, 1);
   }

   protected override void DisposeInternal()
   {
      _connection?.Dispose();
      base.DisposeInternal();
   }

   [PCT] public void it_runs_two_hundred_synchronous_commands_one_after_the_other()
   {
      if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) Assert.Skip("SQLite has no socket.");
      TheLinuxSocketRace.SkipOnLinuxWhenTheDatabaseIsPostgreSql();
      EveryThreadPoolThreadHeld.Run(() => ResultsOfSynchronousCommandsOneAfterTheOther(_connection!, SynchronousCommands))
                               .Must().Satisfy(results => results.Count == SynchronousCommands && results.All(it => "synchronously".Equals(it)));
   }
}
