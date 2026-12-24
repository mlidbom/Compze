using Compze.DependencyInjection;
using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Tests.Infrastructure.Hosting;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>Controls which addresses a real registry advertises to one endpoint. A tuery served only by each
/// advertised peer witnesses whether the discovering endpoint has installed or retired its route.</summary>
sealed class ControlledEndpointDiscovery : IDisposable
{
   readonly TemporaryEndpointRegistry _registry;
   internal InterprocessEndpointRegistry Registry => _registry.Registry;
   Peer[] _advertised = [];

   internal ControlledEndpointDiscovery() : this(TimeProvider.System) {}

   ///<summary>The interval at which an endpoint reconciles its connections with the registry passes on <paramref name="clock"/>. Announcing<br/>
   /// and retracting an address has it reconcile them at once, also while the clock stands still.</summary>
   internal ControlledEndpointDiscovery(TimeProvider clock) => _registry = new TemporaryEndpointRegistry(clock);

   internal sealed class Peer(Endpoint endpoint, Type tuery, EndpointAddress? via = null)
   {
      internal EndpointId Id { get; } = endpoint.ServiceLocator.Resolve<EndpointConfiguration>().Id;
      internal EndpointAddress Address { get; } = via ?? endpoint.Address!;
      internal Type Tuery { get; } = tuery;
   }

   internal async Task DiscoverAsync(IEndpoint observer, params Peer[] peers)
   {
      var removed = _advertised.Where(old => peers.All(it => it.Id != old.Id)).ToList();
      foreach(var peer in removed) Registry.RetractEndpointAddress(peer.Id, peer.Address);
      foreach(var peer in peers) Registry.AnnounceEndpointAddress(peer.Id, peer.Address);
      _advertised = peers;

      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
      foreach(var peer in removed)
         if(peers.All(it => it.Tuery != peer.Tuery))
            await AwaitRetiredRouteAsync(observer, peer.Tuery, timeout.Token);
      foreach(var peer in peers)
         await observer.AwaitReadinessAsync(ReadinessTypes.From(peer.Tuery), timeout.Token);
   }

   static async Task AwaitRetiredRouteAsync(IEndpoint observer, Type tuery, CancellationToken cancellationToken)
   {
      while(await HasRouteAsync(observer, tuery, cancellationToken)) await Task.Yield();
   }

   ///<summary>Whether <paramref name="observer"/> has a route for <paramref name="tuery"/> at this moment. It waits for nothing, whatever clock the<br/>
   /// observer runs on.</summary>
   internal static async Task<bool> HasRouteAsync(IEndpoint observer, Type tuery, CancellationToken cancellationToken)
   {
      cancellationToken.ThrowIfCancellationRequested();
      try
      {
         await observer.AwaitReadinessAsync(ReadinessTypes.From(tuery), cancellationToken, TimeSpan.Zero);
         return true;
      }
      catch(EndpointNotReadyException) { return false; }
   }

   public void Dispose() => _registry.Dispose();
}
