using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Administration;

///<summary>The administration of the endpoint it is resolved from: seeing what its inbox holds, such as the tessages it marked<br/>
/// failed, and acting on it, such as retrying one. Every endpoint's container has one, as a singleton.</summary>
///<remarks>The administration API is a typermedia API: its resources are reached by navigating from<br/>
/// <see cref="EndpointAdministration.Start"/> on <see cref="ThisEndpoint"/>, one step at a time or with a<br/>
/// <see cref="NavigationSpecification"/>.</remarks>
public interface ITessagingAdministration
{
   //review-naming:administration: ITessagingAdministration, and ThisEndpoint, are names chosen, not decided.

   ///<summary>Navigates this endpoint's own administration API, in its own process, from <see cref="EndpointAdministration.Start"/>.<br/>
   /// Refuses any tuery or tommand that isn't of the administration API, and navigating within a transaction.</summary>
   IRemoteTypermediaNavigator ThisEndpoint { get; }
}
