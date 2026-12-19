using Compze.Must;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>Both endpoints' process locks ping their sessions every 30 seconds on the endpoints' clock, which the specification advances to<br/>
/// their next pings, and the database server holds those pings.</summary>
public class When_a_database_process_lock_keepalive_is_blocked() : ExactlyOnceSenderAndReceiverSpecification(null, new RunningFakeTimeProvider())
{
   static readonly TimeSpan TheKeepaliveInterval = TimeSpan.FromSeconds(30);

   [PCT] public async Task an_orderly_stop_interrupts_its_ping_and_a_lost_connection_under_a_live_endpoint_still_stops_it_fatally()
   {
      await StartHostAsync();
      await using var releasing = await ServerDatabaseCommandBlocker.HoldAsync(SendersDatabase, sql => sql == "SELECT 1");
      await using var losing = await ServerDatabaseCommandBlocker.HoldAsync(ReceiversDatabase, sql => sql == "SELECT 1");
      TheEndpointsClock.Advance(TheKeepaliveInterval);
      var patience = TimeSpan.FromSeconds(15);
      await Task.WhenAll(releasing.AwaitBlockedAsync(patience), losing.AwaitBlockedAsync(patience));

      await Sender.StopAsync(new CancellationToken(canceled: true)).WaitAsync(TimeSpan.FromSeconds(10));
      Sender.Stopped.IsCompletedSuccessfully.Must().BeTrue();
      await losing.DisconnectBlockedSessionAsync();
      var lost = await AwaitTheReceiversFatalStopAsync(TimeSpan.FromSeconds(15));
      lost.ToString().Must().Contain("database session holding the process lock");
      //The receiver's Stopped task reported the lost session, and the specification awaited it, so disposing the host doesn't throw it.
      ((await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync())?.ToString()).Must().BeNull();
   }
}
