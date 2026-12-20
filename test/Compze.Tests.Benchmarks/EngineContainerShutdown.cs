using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine;

namespace Compze.Tests.Benchmarks;

///<summary>Shuts down a container that composes a <see cref="ILocalTessagingEngine"/> as an application does: the engine stops first,<br/>
/// then the container is disposed.</summary>
static class EngineContainerShutdown
{
   extension(IDependencyInjectionContainer @this)
   {
      internal async Task StopEngineAndDisposeAsync()
      {
         await @this.RootResolver.Resolve<ILocalTessagingEngine>().StopAsync();
         await @this.DisposeAsync();
      }
   }
}
