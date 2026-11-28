namespace Compze.Tessaging.Administration;

///<summary>The administration of the endpoint it is resolved from: seeing what its inbox holds, such as the tessages it marked<br/>
/// failed, and acting on it, such as retrying one. Every endpoint's container has one, as a singleton.</summary>
///<remarks>The administration API is a typermedia API of its own: its resources are reached with the tueries on<br/>
/// <see cref="EndpointAdministration"/>, and with those the resources hold, on <see cref="ThisEndpoint"/>.</remarks>
public interface ITessagingAdministration
{
   //review-naming:administration: ITessagingAdministration, and ThisEndpoint, are names chosen, not decided.

   ///<summary>Navigates this endpoint's own administration API, in its own process.</summary>
   IAdministrationNavigator ThisEndpoint { get; }
}
