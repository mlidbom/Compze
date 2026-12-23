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
   }
}
