using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>What only a test declares on an <see cref="ILocalTessagingEngineBuilder"/>: a container's, or an endpoint's, since an<br/>
/// <see cref="EndpointBuilder"/> is one.</summary>
public static class LocalTessagingEngineBuilderTestingExtensions
{
   extension(ILocalTessagingEngineBuilder @this)
   {
      ///<summary>Lets a container or an endpoint have handlers that take what the container can't supply, which otherwise fails the<br/>
      /// endpoint's build, or the container's first use of its handlers. For a test that declares all of an application's handlers, and<br/>
      /// registers only the components that the part it tests needs. A handler that lacks something fails when it runs.</summary>
      ///<remarks>A test that declares this doesn't notice a component that the application forgot to register. Have another test<br/>
      /// compose the application as production does.</remarks>
      public void AllowHandlersWithMissingDependencies()
      {
         //review-naming: AllowHandlersWithMissingDependencies, after MemoryImageStateStore's AllowNonAtomicCommitsWithDatabase (Claude, 2026-12-23).
         @this.RegisterTessageBusHandlers(handle => handle.AllowMissingDependencies());
      }
   }
}
