using Compze.DependencyInjection;
using Compze.Hosting.SameMachine;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.Exceptions;

namespace Compze.Tessaging.Specifications.BestEffort;

///<summary>Controls which addresses a real registry advertises to one endpoint. A tuery served only by each
/// advertised peer witnesses whether the discovering endpoint has installed or retired its route.</summary>
sealed class ControlledEndpointDiscovery : IDisposable
{
   internal InterprocessEndpointRegistry Registry { get; } = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(
      Guid.NewGuid().ToString(), Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry")));
   Peer[] _advertised = [];

   internal sealed class Peer(Endpoint endpoint, Type tuery, EndpointAddress? via = null)
   {
      internal EndpointId Id { get; } = endpoint.ServiceLocator.Resolve<EndpointConfiguration>().Id;
      internal EndpointAddress Address { get; } = via ?? endpoint.Address!;
      internal Type Tuery { get; } = tuery;
   }

   internal async Task DiscoverAsync(IEndpoint observer, params Peer[] peers)
   {
      var removed = _advertised.Where(old => peers.All(it => it.Id != old.Id)).ToList();
      foreach(var peer in removed) Registry.RetractEndpointAddress(peer.Id);
      foreach(var peer in peers) Registry.AnnounceEndpointAddress(peer.Id, peer.Address);
      _advertised = peers;

      using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
      foreach(var peer in removed)
         if(peers.All(it => it.Tuery != peer.Tuery))
            await AwaitRetiredRouteAsync(observer, peer.Tuery, patience.Token);
      foreach(var peer in peers)
         await observer.AwaitReadinessAsync(ReadinessTypes.These(peer.Tuery), patience.Token);
   }

   static async Task AwaitRetiredRouteAsync(IEndpoint observer, Type tuery, CancellationToken patience)
   {
      var witness = ReadinessTypes.These(tuery);
      while(true)
      {
         patience.ThrowIfCancellationRequested();
         try { await observer.AwaitReadinessAsync(witness, patience, TimeSpan.FromMilliseconds(1)); }
         catch(EndpointNotReadyWithinPatienceException) { return; }
         await Task.Yield();
      }
   }

   public void Dispose()
   {
      Registry.Delete();
      Registry.Dispose();
   }
}
