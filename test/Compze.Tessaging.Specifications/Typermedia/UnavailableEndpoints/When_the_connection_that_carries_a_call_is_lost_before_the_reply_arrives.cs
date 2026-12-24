using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Caller discovers the Server through a relay. The relay holds the Server's reply to a call, and loses the Caller's connection rather<br/>
/// than forward the reply. So the Caller can't know whether the Server has executed the call, as when the Server's process is killed.</summary>
public abstract partial class When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives : ReplacedServerSpecification
{
   DeliveryRelay _relay = null!;

   protected override async Task<EndpointAddress> GetDiscoveredAddressAsync(BestEffortEndpoint server)
   {
      _relay = await StartRelayAsync(server);
      return _relay.Address;
   }

   ///<summary>Has the relay hold the Server's reply to the next call. Dropping the reply loses the connection.</summary>
   DeliveryRelay.Interruption HoldNextReply() => _relay.Interrupt(DeliveryRelay.Exchange.Other, DeliveryRelay.At.Reply);

   ///<summary>Starts <paramref name="call"/>, and waits until the Server has executed it and the relay holds the reply.</summary>
   async Task<CallAwaitingReply<TResult>> StartUntilReplyIsHeldAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var reply = HoldNextReply();
      var outcome = call(Navigator);
      await reply.Arrived;
      return new CallAwaitingReply<TResult>(outcome, reply);
   }

   ///<summary>Starts <paramref name="call"/>, and once the Server has executed it, loses its connection, and has the Caller reach no process at the<br/>
   /// Server's address any more. Asserts that the call goes on.</summary>
   private protected override async Task<Task<TResult>> StartWaitingCallAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var outcome = (await StartUntilReplyIsHeldAsync(call)).Outcome;
      _relay.Block().EndConnections();
      await AwaitRouteClosedAsync(outcome);
      AssertStillWaiting(outcome);
      return outcome;
   }

   sealed class CallAwaitingReply<TResult>(Task<TResult> outcome, DeliveryRelay.Interruption reply)
   {
      readonly DeliveryRelay.Interruption _reply = reply;
      internal Task<TResult> Outcome { get; } = outcome;
      internal void LoseConnection() => _reply.Drop();
      internal void ForwardReply() => _reply.Forward();
   }
}
