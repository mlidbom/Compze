using System.Runtime.CompilerServices;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.SystemBX;
using Compze.Tessaging.Engine;

namespace Compze.Tests.Common.Wiring;

///<summary>Shuts down a container that composes a <see cref="ILocalTessagingEngine"/> as an application does: the engine stops first, so<br/>
/// that its observers finish in scopes of the container, then the container is disposed.</summary>
public static class ContainersComposingAnEngine
{
   static readonly ConditionalWeakTable<IDependencyInjectionContainer, object> ShutDownAlready = new();

   extension(IDependencyInjectionContainer @this)
   {
      ///<summary>Stops the container's <see cref="ILocalTessagingEngine"/>, unless its stop has ended already, then disposes the container,<br/>
      /// even when the stop fails. A stop that has ended reported what it failed on to whoever awaited it. Shutting down a container<br/>
      /// that this shut down before does nothing, as disposing a disposed container does.</summary>
      public async Task StopTheEngineAndDisposeAsync()
      {
         if(!ShutDownAlready.TryAdd(@this, new object())) return;
         await FailureGatherer.RunEachAsync("Both the engine's stop and the container's disposal failed.",
                                            @this.StopTheEngineAsync,
                                            () => @this.DisposeAsync().AsTask());
      }

      ///<summary>Stops the container's <see cref="ILocalTessagingEngine"/>, unless its stop has ended already, which reported what it<br/>
      /// failed on to whoever awaited it.</summary>
      public async Task StopTheEngineAsync()
      {
         var engine = @this.RootResolver.Resolve<ILocalTessagingEngine>();
         if(!engine.Stopped.IsCompleted) await engine.StopAsync();
      }

      ///<summary>Runs <paramref name="use"/> with the container, then <see cref="StopTheEngineAndDisposeAsync"/>, even when<br/>
      /// <paramref name="use"/> throws: what <c>await using</c> does for a container whose engine needs no stop first.</summary>
      public async Task UseThenStopTheEngineAndDisposeAsync(Action<IDependencyInjectionContainer> use)
      {
         try { use(@this); }
         finally { await @this.StopTheEngineAndDisposeAsync(); }
      }
   }
}
