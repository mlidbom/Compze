using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration._private;

///<summary>The link to an endpoint's <see cref="EndpointAdministration"/>, which creates its result where it is navigated.</summary>
class EndpointAdministrationStart : Remotable.NonTransactional.Tueries.Tuery<EndpointAdministration>, IRemotableCreateMyOwnResultTuery<EndpointAdministration>, IAdministrationTessage
{
   public EndpointAdministration CreateResult() => new();
}
