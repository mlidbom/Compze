using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private;

///<summary>The tommand that retries a tessage an endpoint's inbox marked failed — see <see cref="FailedTessageResource.Retry"/>.</summary>
///<remarks>Addressed to the endpoint that marked the tessage failed: other endpoints that receive the same tevent hold it under the<br/>
/// same tessage id.</remarks>
class RetryFailedTessageTommand : Remotable.AtMostOnce.EndpointAddressedTypermediaTommand, IAdministrationTommand, IAdministrationTessage
{
   readonly TessageId _failedTessage;

   internal RetryFailedTessageTommand(EndpointId administeredEndpoint, TessageId failedTessage) : base(administeredEndpoint) => _failedTessage = failedTessage;

   async Task IAdministrationTommand.ExecuteAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken) =>
      await endpoint.Inbox.RetryAsync(_failedTessage, cancellationToken).caf();
}
