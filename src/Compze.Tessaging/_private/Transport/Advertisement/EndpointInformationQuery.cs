using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging._private.Transport.Advertisement;

///<summary>Requests the endpoint identity and advertised tessage types for an address so the connecting<br/>
/// endpoint can build its routes.</summary>
class EndpointInformationQuery : ITuery<EndpointInformation>;
