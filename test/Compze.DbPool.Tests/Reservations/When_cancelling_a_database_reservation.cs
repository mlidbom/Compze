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
using static Compze.Must.MustActions;

namespace Compze.DbPool.Tests.Reservations;

public class When_cancelling_a_database_reservation : UniversalTestBase
{
   readonly IDependencyInjectionContainer _sqlite = DIContainer.Microsoft.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.SqliteMemoryDbPoolSqlLayer()).Build();

   protected override async Task DisposeAsyncInternal() => await _sqlite.DisposeAsync();

   [XF] public async Task a_waiter_on_an_exhausted_pool_can_leave_before_the_database_is_released()
   {
      var layer = new OneSqliteDatabase(_sqlite.Resolve<IDbPoolSqlLayer>());
      await using var holder = PoolUsing(layer);
      await using var contender = PoolUsing(layer);
      holder.Resolve<DbPool>().ConnectionStringFor("held");
      var pool = contender.Resolve<DbPool>();
      using var cancellation = new CancellationTokenSource();
      var started = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      var wait = TaskCE.RunOnDedicatedThreadAsync(() =>
      {
         started.AwaitPassThrough();
         return pool.ConnectionStringFor("waiting", cancellation.Token);
      });
      await started.AwaitPassedThroughCountEqualToAsync(1);
      cancellation.CancelAfter(TimeSpan.FromMilliseconds(50));
      await AssertCancelledAsync(wait, cancellation.Token);

      await holder.DisposeAsync();
      AssertUsable(pool.ConnectionStringFor("waiting"));
   }

   [XF] public async Task cancelling_reset_or_a_wait_for_that_preparation_leaves_the_reservation_available_for_retry()
   {
      var layer = new OneSqliteDatabase(_sqlite.Resolve<IDbPoolSqlLayer>());
      layer.ResetGate.Close();
      await using var container = PoolUsing(layer);
      var pool = container.Resolve<DbPool>();
      using var preparing = new CancellationTokenSource();
      using var waiting = new CancellationTokenSource();
      var reset = TaskCE.RunOnDedicatedThreadAsync(() => pool.ConnectionStringFor("same", preparing.Token));
      await layer.ResetGate.AwaitQueueLengthEqualToAsync(1);
      var wait = TaskCE.RunOnDedicatedThreadAsync(() => pool.ConnectionStringFor("same", waiting.Token));
      waiting.CancelAfter(TimeSpan.FromMilliseconds(50));
      await AssertCancelledAsync(wait, waiting.Token);
      reset.IsCompleted.Must().BeFalse();

      await preparing.CancelAsync();
      await AssertCancelledAsync(reset, preparing.Token);
      layer.ResetGate.Open();
      AssertUsable(pool.ConnectionStringFor("same"));
   }

   static async Task AssertCancelledAsync(Task wait, CancellationToken token) =>
      (await InvokingAsync(() => wait.WaitAsync(TimeSpan.FromSeconds(5))).Must().ThrowAsync<OperationCanceledException>())
      .Which.CancellationToken.Must().Be(token);

   static void AssertUsable(string connectionString)
   {
      using var connection = new SqliteConnection(connectionString);
      connection.Open();
      using var command = connection.CreateCommand();
      command.CommandText = "SELECT 42";
      command.ExecuteScalar().Must().Be(42L);
   }

   static IDependencyInjectionContainer PoolUsing(OneSqliteDatabase layer) => DIContainer.Microsoft.CreateTestingContainerBuilder()
      ._mutate(it => it.Registrar.DbPool().Register(Singleton.For<IDbPoolSqlLayer>().Instance(layer))).Build();

   sealed class OneSqliteDatabase(IDbPoolSqlLayer sqlite) : IDbPoolSqlLayer
   {
      internal IThreadGate ResetGate { get; } = IThreadGate.NewOpen(WaitTimeout.Seconds(10));
      public int MaximumNumberOfDatabases => 1;
      public string ConnectionStringFor(DbPoolDatabase db) => sqlite.ConnectionStringFor(db);
      public void ResetDatabase(DbPoolDatabase db, CancellationToken cancellationToken)
      {
         ResetGate.AwaitPassThrough(cancellationToken);
         sqlite.ResetDatabase(db, cancellationToken);
      }

      public void EnsureDatabaseExistsAndIsEmpty(DbPoolDatabase db, CancellationToken cancellationToken) =>
         throw new InvalidOperationException("Cancellation of a reset must not start database recovery.");

      public void Dispose(IReadOnlyList<DbPoolDatabase> reservedDatabases) => sqlite.Dispose(reservedDatabases);
   }
}
