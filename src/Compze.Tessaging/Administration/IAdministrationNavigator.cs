namespace Compze.Tessaging.Administration;

///<summary>Navigates an endpoint's administration API: gets what a tuery of it answers, and posts a tommand of it. It takes only<br/>
/// the administration API's tueries and tommands, so it can't be handed a tessage of the application's typermedia APIs, nor<br/>
/// the application's navigator one of the administration API's.</summary>
///<remarks>Entry tueries are on <see cref="EndpointAdministration"/>; each resource holds the tueries and tommands that go on<br/>
/// from it, such as <see cref="FailedTessagesPage.Next"/> and <see cref="FailedTessage.Retry"/>. Navigating within a<br/>
/// transaction fails, as it does on every navigator of remote APIs.</remarks>
public interface IAdministrationNavigator
{
   //review-naming:administration: IAdministrationNavigator, as Magnus approved on topic 6 of the administration bus's helper.

   ///<summary>Gets what <paramref name="tuery"/> answers.</summary>
   Task<TResult> GetAsync<TResult>(IAdministrationTuery<TResult> tuery) where TResult : class;

   ///<summary>Posts <paramref name="tommand"/>, and completes once the endpoint has acted on it.</summary>
   Task PostAsync(IAdministrationTommand tommand);
}
