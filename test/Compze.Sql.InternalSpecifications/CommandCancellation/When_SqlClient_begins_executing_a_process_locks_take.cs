using Compze.DependencyInjection;
using Compze.Must;
using Compze.Internals.Sql.Common.ProcessLocks;
using Compze.Threading;
using Xunit;
using Compze.Sql.InternalSpecifications.TestInfrastructure;
using static Compze.Must.MustActions;

namespace Compze.Sql.InternalSpecifications.CommandCancellation;

public class When_SqlClient_begins_executing_a_process_locks_take
{
   [EachSqlLayerTheory] public async Task cancellation_reaches_the_caller_with_its_token()
   {
      if(EachSqlLayerTheoryAttribute.SqlLayer != SqlLayer.MsSql) Assert.Skip("This specification interrupts SqlClient's BeginExecute event.");

      await using var database = DomainDatabaseOnTheCurrentSqlLayer.WithItsProcessLocksNamed(nameof(When_SqlClient_begins_executing_a_process_locks_take));
      var locks = database.Container.Resolve<IDatabaseProcessLocks>();
      const string lockName = "The lock";
      await CreateTheHolderTableByTakingTheLockOnce();
      var databaseName = await database.NameOnTheServerAsync();
      using var cancellation = new CancellationTokenSource();

      (await InvokingAsync(() => CancelSqlClientCommandAtBeginExecute.OfTheFirstCommandOn(databaseName, cancellation, TakeTheLock))
               .Must().ThrowAsync<OperationCanceledException>()).Which.CancellationToken.Must().Be(cancellation.Token);

      Task<bool> TakeTheLock(CancellationToken cancellationToken) =>
         locks.TryRunHoldingAsync(lockName, "being cancelled", WaitTimeout.Zero, _ => Task.CompletedTask, cancellationToken);

      Task CreateTheHolderTableByTakingTheLockOnce() => TakeTheLock(TestContext.Current.CancellationToken);
   }
}
