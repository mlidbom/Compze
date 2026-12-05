using Compze.DbPool.Sqlite;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.xUnitBDD;
using Microsoft.Data.Sqlite;
using Xunit;
using static Compze.Must.MustActions;

namespace Compze.DbPool.Tests.Reservations;

[Collection(nameof(NonParallelCollection))]
public class When_cancelling_a_database_reservation : UniversalTestBase
{
   [XF] public async Task a_waiter_on_an_exhausted_pool_can_leave_before_the_databases_are_released()
   {
      await using var holder = CreateSqlitePool();
      await using var contender = CreateSqlitePool();
      FillThePool(holder);

      var pool = contender.Resolve<IDbPool>();
      using var cancellation = new CancellationTokenSource();
      var started = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      var wait = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         started.AwaitPassThrough();
         return pool.ConnectionStringFor("waiting", cancellation.Token);
      });
      await started.AwaitPassedThroughCountEqualToAsync(1, cancellationToken: TestContext.Current.CancellationToken);
      cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));
      (await InvokingAsync(() => wait.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken))
         .Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);

      await holder.DisposeAsync();
      await using var connection = new SqliteConnection(await pool.ConnectionStringForAsync("waiting", TestContext.Current.CancellationToken));
      await connection.OpenAsync(TestContext.Current.CancellationToken);
      await using var command = connection.CreateCommand();
      command.CommandText = "SELECT 42";
      (await command.ExecuteScalarAsync(TestContext.Current.CancellationToken)).Must().Be(42L);
   }

   ///<summary>The SQLite file pool is machine-wide. When another test process holds some of its databases, release ours<br/>
   /// promptly and let that process finish.</summary>
   static void FillThePool(IDependencyInjectionContainer holder)
   {
      var pool = holder.Resolve<IDbPool>();
      var capacity = holder.Resolve<IDbPoolSqlLayer>().MaximumNumberOfDatabases;
      for(var index = 0; index < capacity; index++)
      {
         using var waitForFreeDatabase = new CancellationTokenSource(TimeSpan.FromSeconds(3));
         try { pool.ConnectionStringFor($"exhausting the SQLite pool {index}", waitForFreeDatabase.Token); }
         catch(OperationCanceledException) when(waitForFreeDatabase.IsCancellationRequested)
         {
            Assert.Skip($"Reserved {index} of {capacity} SQLite databases. Another reservation or reset still held up the next one.");
         }
      }
   }

   static IDependencyInjectionContainer CreateSqlitePool() => DIContainer.Microsoft.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.DbPool(TimeSpan.FromMinutes(2)).SqliteDbPoolSqlLayer()).Build();
}
