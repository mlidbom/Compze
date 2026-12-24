using System.Runtime.CompilerServices;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SystemBX;
using Compze.Tessaging.Engine;

namespace Compze.Tessaging.Tests.Infrastructure.Wiring;

///<summary>Shuts down a container that composes a <see cref="ILocalTessagingEngine"/> as an application does: the engine stops first, so<br/>
/// that its observers finish in scopes of the container, then the container is disposed.</summary>
public static class EngineContainerShutdown
{
   static readonly ConditionalWeakTable<IDependencyInjectionContainer, object> ShutdownRequests = new();

   extension(IDependencyInjectionContainer @this)
   {
      ///<summary>Stops the container's <see cref="ILocalTessagingEngine"/>, unless its stop has ended already, then disposes the container,<br/>
      /// even when the stop fails. A stop that has ended reported what it failed on to whoever awaited it. Shutting down a container<br/>
      /// that this shut down before does nothing, as disposing a disposed container does.</summary>
      public async Task StopEngineAndDisposeAsync()
      {
         if(!ShutdownRequests.TryAdd(@this, new object())) return;
         await FailureGatherer.RunEachAsync("Both the engine's stop and the container's disposal failed.",
                                            @this.StopEngineAsync,
                                            () => @this.DisposeAsync().AsTask());
      }

      ///<summary>Stops the container's <see cref="ILocalTessagingEngine"/>, unless its stop has ended already, which reported what it<br/>
      /// failed on to whoever awaited it.</summary>
      public async Task StopEngineAsync()
      {
         var engine = @this.RootResolver.Resolve<ILocalTessagingEngine>();
         if(!engine.Stopped.IsCompleted) await engine.StopAsync();
      }

      ///<summary>Runs <paramref name="use"/> with the container, then <see cref="StopEngineAndDisposeAsync"/>, even when<br/>
      /// <paramref name="use"/> throws: what <c>await using</c> does for a container whose engine needs no stop first.</summary>
      public async Task UseThenStopEngineAndDisposeAsync(Action<IDependencyInjectionContainer> use)
      {
         try { use(@this); }
         finally { await @this.StopEngineAndDisposeAsync(); }
      }
   }
}
