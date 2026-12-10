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
   readonly RemoteCallDeadline _deadline;

   ///<summary>A navigation on <paramref name="navigator"/>. Without a <paramref name="deadline"/>, the whole navigation, every<br/>
   /// step included, gets <see cref="RemoteCallDeadline.Default"/>'s time from now.</summary>
   internal OngoingNavigation(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline? deadline)
   {
      _navigator = navigator;
      _cancellationToken = cancellationToken;
      _deadline = deadline ?? RemoteCallDeadline.Default;
   }

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery) where TResult : class => _navigator.Get(tuery, _cancellationToken, _deadline);
   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand) where TResult : class => _navigator.Post(tommand, _cancellationToken, _deadline);
   public void Post(IAtMostOnceTypermediaTommand tommand) => _navigator.Post(tommand, _cancellationToken, _deadline);

   public Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery) where TResult : class => _navigator.GetAsync(tuery, _cancellationToken, _deadline);
   public Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand) where TResult : class => _navigator.PostAsync(tommand, _cancellationToken, _deadline);
   public Task PostAsync(IAtMostOnceTypermediaTommand tommand) => _navigator.PostAsync(tommand, _cancellationToken, _deadline);

   public void ThrowIfTheNextStepCannotStart() => _deadline.ThrowIfCannotStart(_cancellationToken);
}
