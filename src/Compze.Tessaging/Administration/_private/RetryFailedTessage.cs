using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private;

///<summary>The tommand that retries a tessage an endpoint's inbox marked failed — see <see cref="FailedTessage.Retry"/>.</summary>
class RetryFailedTessage : Remotable.AtMostOnce.AtMostOnceTypermediaTommand, IAdministrationTommand, IAdministrationTessage
{
   readonly EndpointId _administeredEndpoint;
   readonly TessageId _failedTessage;

   internal RetryFailedTessage(EndpointId administeredEndpoint, TessageId failedTessage)
   {
      _administeredEndpoint = administeredEndpoint;
      _failedTessage = failedTessage;
   }

   async Task IAdministrationTommand.ExecuteAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken)
   {
      //Endpoints that receive the same tevent hold it under the same tessage id.
      State.Assert(endpoint.Id == _administeredEndpoint,
                   () => $"A tommand that retries tessage {_failedTessage}, which endpoint {_administeredEndpoint} marked failed, was posted to endpoint {endpoint.Id}. Post it to the endpoint whose administration API it was taken from.");
      await endpoint.Inbox.RetryAsync(_failedTessage, cancellationToken).caf();
   }
}
