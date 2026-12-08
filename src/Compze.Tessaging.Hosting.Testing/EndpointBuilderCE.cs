using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>Controls an endpoint's administration queues for repeatable tests of failure observation.</summary>
public static class EndpointBuilderCE
{
   extension(EndpointBuilder @this)
   {
      ///<summary>Bounds each queue for publishing or observing administration tevents to <paramref name="capacity"/> items.</summary>
      public void LimitAdministrationTeventQueuesTo(int capacity)
      {
         //review-naming: LimitAdministrationTeventQueuesTo lets a test cause an observable queue overflow.
         @this.LimitAdministrationTeventQueuesTo(capacity);
      }
   }
}
