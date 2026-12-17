using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia._private;

///<summary>One navigation of a <see cref="NavigationSpecification"/> or a <see cref="NavigationSpecification{TResult}"/> on an<br/>
/// <see cref="IRemotableTypermediaNavigator"/>: each step a call on the navigator, with the navigation's cancellation token and<br/>
/// deadline.</summary>
#pragma warning disable CA1068 // The caller's token precedes the optional deadline, as on every navigation entry point.
sealed class OngoingNavigation : IOngoingNavigation
{
   readonly IRemotableTypermediaNavigator _navigator;
   readonly CancellationToken _cancellationToken;
   readonly RemoteCallBudget _budget;

   ///<summary>A navigation on <paramref name="navigator"/>. Without a <paramref name="deadline"/>, the whole navigation, every<br/>
   /// step included, gets five minutes from now on the navigator's clock.</summary>
   internal OngoingNavigation(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline? deadline)
   {
      _navigator = navigator;
      _cancellationToken = cancellationToken;
      _budget = RemoteCallBudget.Starting(deadline, navigator.Clock);
   }

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery) where TResult : class => _navigator.Get(tuery, _cancellationToken, _budget.Deadline);
   public TResult Post<TResult>(IRemotableTypermediaTommand<TResult> tommand) where TResult : class => _navigator.Post(tommand, _cancellationToken, _budget.Deadline);
   public void Post(IRemotableTypermediaTommand tommand) => _navigator.Post(tommand, _cancellationToken, _budget.Deadline);

   public Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery) where TResult : class => _navigator.GetAsync(tuery, _cancellationToken, _budget.Deadline);
   public Task<TResult> PostAsync<TResult>(IRemotableTypermediaTommand<TResult> tommand) where TResult : class => _navigator.PostAsync(tommand, _cancellationToken, _budget.Deadline);
   public Task PostAsync(IRemotableTypermediaTommand tommand) => _navigator.PostAsync(tommand, _cancellationToken, _budget.Deadline);

   public void ThrowIfTheNextStepCannotStart() => _budget.ThrowIfCannotStart(_cancellationToken);
}
