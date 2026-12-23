using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>What only a test declares on an endpoint's builder.</summary>
public static class EndpointBuilderTestingExtensions
{
   extension(EndpointBuilder @this)
   {
      ///<summary>Bounds each queue for publishing or observing administration tevents to <paramref name="capacity"/> items.</summary>
      public void LimitAdministrationTeventQueuesTo(int capacity)
      {
         @this.SetAdministrationTeventQueueCapacity(capacity);
      }

      ///<summary>Lets the endpoint be built with handlers whose dependencies its container can't supply, which otherwise fails its<br/>
      /// build. For a test that builds an application's whole endpoint, and registers only the components that the part it tests<br/>
      /// needs. A handler that lacks something fails when it runs.</summary>
      ///<remarks>A test that declares this doesn't notice a component that the application forgot to register. Have another test build<br/>
      /// the endpoint as production does.</remarks>
      public void AllowHandlersWithMissingDependencies()
      {
         //review-naming: AllowHandlersWithMissingDependencies, after MemoryImageStateStore's AllowNonAtomicCommitsWithDatabase (Claude, 2026-12-23).
         @this.AllowHandlersWithMissingDependencies();
      }
   }
}
