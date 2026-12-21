namespace Compze.Tessaging.Administration;

///<summary>Navigates an endpoint's administration API: gets the result of a tuery of it, and posts a tommand of it. It takes only<br/>
/// the administration API's tueries and tommands, so it can't be passed a tessage of the application's typermedia APIs, nor<br/>
/// the application's navigator one of the administration API's.</summary>
///<remarks>Entry tueries are on <see cref="EndpointAdministration"/>; each resource holds the tueries and tommands that go on<br/>
/// from it, such as <see cref="FailedTessagesPage.Next"/> and <see cref="FailedTessageResource.Retry"/>. Navigating within a<br/>
/// transaction fails, as it does on every navigator of remote APIs.</remarks>
public interface IAdministrationNavigator
{
   //review-naming:administration: IAdministrationNavigator, as Magnus approved on topic 6 of the administration bus's helper.

   ///<summary>Gets the result of <paramref name="tuery"/>.</summary>
   ///<param name="tuery">What to get, such as a page of the tessages the endpoint's inbox marked failed.</param>
   ///<param name="cancellationToken">Ends the wait for the result, such as a page read blocked by the database.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the result came.</exception>
   Task<TResult> GetAsync<TResult>(IAdministrationTuery<TResult> tuery, CancellationToken cancellationToken = default) where TResult : class;

   ///<summary>Posts <paramref name="tommand"/>, and completes once the endpoint has acted on it.</summary>
   ///<param name="tommand">The act, such as a retry of a tessage the endpoint's inbox marked failed.</param>
   ///<param name="cancellationToken">Ends the wait while the endpoint has not yet acted: a cancelled retry leaves the tessage<br/>
   /// marked failed, to be retried again. A retry the endpoint has recorded completes, cancelled or not, and the tessage is<br/>
   /// handled again.</param>
   ///<exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled before the endpoint had acted.</exception>
   Task PostAsync(IAdministrationTommand tommand, CancellationToken cancellationToken = default);
}
