using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

public class When_a_database_process_lock_keepalive_is_blocked() : ExactlyOnceSenderAndReceiverSpecification(null)
{
   [PCT] public async Task an_orderly_stop_interrupts_its_ping_and_a_lost_connection_under_a_live_endpoint_still_stops_it_fatally()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.PgSql or SqlLayer.MySql, "SQLite holds process ownership without a database server session.");
      await StartHostAsync();
      var pool = Sender.ServiceLocator.Resolve<DbPool.IDbPool>();
      await using var releasing = await ServerDatabaseCommandBlocker.HoldAsync(await pool.ConnectionStringForAsync(SendersId.ToString()), sql => sql == "SELECT 1");
      await using var losing = await ServerDatabaseCommandBlocker.HoldAsync(await pool.ConnectionStringForAsync(ReceiversId.ToString()), sql => sql == "SELECT 1");
      var firstPing = TimeSpan.FromSeconds(45);
      await Task.WhenAll(releasing.AwaitBlockedAsync(firstPing), losing.AwaitBlockedAsync(firstPing));

      await Sender.StopAsync(new CancellationToken(canceled: true)).WaitAsync(TimeSpan.FromSeconds(10));
      Sender.Stopped.IsCompletedSuccessfully.Must().BeTrue();
      await losing.DisconnectBlockedSessionAsync();
      var lost = await InvokingAsync(() => Receiver.Stopped.WaitAsync(TimeSpan.FromSeconds(15))).Must().ThrowAsync<Exception>();
      lost.Which.ToString().Must().Contain("database session holding the process lock");
      (await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync()).Must().NotBeNull();
   }
}
