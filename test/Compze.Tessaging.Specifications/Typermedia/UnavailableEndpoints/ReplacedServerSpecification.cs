using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Caller has discovered the Server, and learns nothing of it from its registry when the Server's process goes.</summary>
public abstract class ReplacedServerSpecification : CallerSpecification
{
   ///<summary>The process of the Server that the Caller has discovered.</summary>
   private protected ServerInstance Server { get; private set; } = null!;

   ///<summary>The clock on which the first process of the Server measures time.</summary>
   protected virtual TimeProvider ServerClock => TimeProvider.System;

   ///<summary>Where the Caller discovers <paramref name="server"/>.</summary>
   protected virtual Task<EndpointAddress> GetDiscoveredAddressAsync(BestEffortEndpoint server) => Task.FromResult(server.Address!);

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      Server = await StartServerInstanceAsync(ServerClock);
      await DiscoverAsync(new ControlledEndpointDiscovery.Peer(Server.Endpoint, typeof(NumberTuery), await GetDiscoveredAddressAsync(Server.Endpoint)));
   }

   ///<summary>Starts a relay that leads to <paramref name="server"/>. Its address stays the same whatever process it leads to later.</summary>
   private protected async Task<DeliveryRelay> StartRelayAsync(BestEffortEndpoint server)
   {
      var relay = await DeliveryRelay.StartAsync(server.Address!);
      Disposables.Add(relay);
      return relay;
   }

   ///<summary>Has the Caller discover <paramref name="next"/>, the Server's next process.</summary>
   private protected Task DiscoverNextProcessAsync(ServerInstance next) => DiscoverAsync(new ControlledEndpointDiscovery.Peer(next.Endpoint, typeof(NumberTuery)));

   ///<summary>Starts <paramref name="call"/>, waits until it has been sent to the Server in vain, and asserts that it goes on. No route leads to the<br/>
   /// Server any more then.</summary>
   private protected virtual async Task<Task<TResult>> StartWaitingCallAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var outcome = call(Navigator);
      await AwaitRouteClosedAsync(outcome);
      AssertStillWaiting(outcome);
      return outcome;
   }

   ///<summary>Waits until no route leads to the Server any more, or <paramref name="call"/> has ended.</summary>
   private protected async Task AwaitRouteClosedAsync(Task call)
   {
      using var timeout = new CancellationTokenSource(WaitTimeout);
      while(!call.IsCompleted && await ControlledEndpointDiscovery.HasRouteAsync(Caller, typeof(RecordNumberTommand), timeout.Token)) await Task.Yield();
   }
}
