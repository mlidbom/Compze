using Compze.Tessaging.Administration._private;

namespace Compze.Tessaging.Administration;

///<summary>A tuery of an endpoint's administration API: what <see cref="EndpointAdministration"/> and the resources hold to reach<br/>
/// a resource, such as a page of the tessages the endpoint's inbox marked failed. Only an <see cref="IAdministrationNavigator"/><br/>
/// takes one, and only Compze implements it.</summary>
public interface IAdministrationTuery<TResult> where TResult : class
{
   ///<summary>What the administered endpoint returns for the tuery.</summary>
   internal Task<TResult> ExecuteAsync(EndpointUnderAdministration endpoint, CancellationToken cancellationToken);
}
