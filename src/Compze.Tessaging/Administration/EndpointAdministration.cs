using Compze.Tessaging.Administration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>Where an endpoint's administration API starts: a link to each part of it.</summary>
public sealed class EndpointAdministration
{
   //review-naming:administration: EndpointAdministration, Start and FailedTessages are names chosen, not decided.

   internal EndpointAdministration() {}

   ///<summary>The link to an endpoint's <see cref="EndpointAdministration"/>. It creates its result where it is navigated, with<br/>
   /// no round trip: the structure of the administration API holds nothing of the endpoint's state.</summary>
   public static IRemotableTuery<EndpointAdministration> Start { get; } = new EndpointAdministrationStart();

   ///<summary>The first page of the tessages the endpoint's inbox marked failed. Empty on a best-effort endpoint, which has no<br/>
   /// inbox.</summary>
   public IRemotableTuery<FailedTessagesPage> FailedTessages { get; } = FailedTessagesPageLink.First;
}
