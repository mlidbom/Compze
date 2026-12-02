using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>Controls an <see cref="Endpoint"/> so a test can observe its peers during downtime.</summary>
public static class EndpointCE
{
   extension(Endpoint endpoint)
   {
      ///<summary>Stops <paramref name="endpoint"/> from listening while leaving its address announced. Its peers still know<br/>
      /// where to send, so a test can observe what happens while delivery is unavailable and after a restart.</summary>
      public Task SimulateDowntimeAsync()
      {
         //review-naming: SimulateDowntimeAsync describes the scenario a test requests.
         return endpoint.StopListeningAsync();
      }
   }
}
