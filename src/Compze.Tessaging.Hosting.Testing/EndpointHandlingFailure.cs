using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.Hosting.Testing;

///<summary>A tessage's handling that failed for good in an endpoint of a <see cref="TestingEndpointHost"/>: the endpoint gave up<br/>
/// on the tessage, as its retry policy says, and marked it failed. A test that means a tessage to fail awaits its failure with<br/>
/// <see cref="TestingEndpointHost.AwaitHandlingFailureAsync{TTessage}"/>, which returns it.</summary>
public sealed class EndpointHandlingFailure
{
   internal EndpointHandlingFailure(EndpointId endpoint, Exception exception)
   {
      Endpoint = endpoint;
      Exception = exception;
   }

   ///<summary>The endpoint that marked the tessage failed.</summary>
   public EndpointId Endpoint { get; }

   ///<summary>What the last attempt to handle the tessage failed with: what its handler threw.</summary>
   public Exception Exception { get; }
}
