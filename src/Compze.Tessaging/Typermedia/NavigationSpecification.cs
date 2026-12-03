using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

#pragma warning disable CA1068 // The navigation entry points and their steps use the navigator's token-before-deadline order.
public abstract class NavigationSpecification
{
   ///<summary>A navigation that posts <paramref name="tommand"/>, which returns nothing, and ends there.</summary>
   public static NavigationSpecification Post(IAtMostOnceTypermediaTommand tommand) => new VoidTommand(tommand);

   ///<summary>A navigation that starts by getting the result of <paramref name="tuery"/>: the step the next one builds on.</summary>
   public static NavigationSpecification<TResult> Get<TResult>(IRemotableTuery<TResult> tuery) where TResult : class => new StartTuery<TResult>(tuery);

   ///<summary>A navigation that starts by posting <paramref name="typermediaTommand"/>, whose result the next step builds on.</summary>
   public static NavigationSpecification<TResult> Post<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand) where TResult : class => new StartTommand<TResult>(typermediaTommand);

   ///<summary>Navigates synchronously, on the calling thread, each step a synchronous call on <paramref name="navigator"/>.</summary>
   public void NavigateOn(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) =>
      Navigate(navigator, cancellationToken, deadline ?? RemoteCallDeadline.Default);

   internal abstract void Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline);
   internal abstract Task NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline);

   class StartTuery<TResult> : NavigationSpecification<TResult> where TResult : class
   {
      readonly IRemotableTuery<TResult> _start;

      internal StartTuery(IRemotableTuery<TResult> start) => _start = start;

      internal override TResult Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline) => navigator.Get(_start, cancellationToken, deadline);

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline) => await navigator.GetAsync(_start, cancellationToken, deadline).caf();
   }

   class StartTommand<TResult> : NavigationSpecification<TResult> where TResult : class
   {
      readonly IAtMostOnceTypermediaTommand<TResult> _start;

      internal StartTommand(IAtMostOnceTypermediaTommand<TResult> start) => _start = start;

      internal override TResult Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline) => navigator.Post(_start, cancellationToken, deadline);

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline) => await navigator.PostAsync(_start, cancellationToken, deadline).caf();
   }

   class VoidTommand(IAtMostOnceTypermediaTommand tommand) : NavigationSpecification
   {
      readonly IAtMostOnceTypermediaTommand _tommand = tommand;

      internal override void Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline) => navigator.Post(_tommand, cancellationToken, deadline);

      internal override async Task NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline) => await navigator.PostAsync(_tommand, cancellationToken, deadline).caf();
   }
}

public abstract class NavigationSpecification<TResult>
{
   ///<summary>Navigates synchronously, on the calling thread, each step a synchronous call on <paramref name="navigator"/>, and<br/>
   /// returns the last step's result.</summary>
   public TResult NavigateOn(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) =>
      Navigate(navigator, cancellationToken, deadline ?? RemoteCallDeadline.Default);

   internal abstract TResult Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline);
   internal abstract Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline);

   public NavigationSpecification<TNext> Select<TNext>(Func<TResult, TNext> select) => new NavigationSpecification<TNext>.SelectTuery<TResult>(this, select);

   public NavigationSpecification Post(Func<TResult, IAtMostOnceTypermediaTommand> next) => new PostVoidTommand<TResult>(this, next);
   public NavigationSpecification<TNext> Get<TNext>(Func<TResult, IRemotableTuery<TNext>> next) where TNext : class => new ContinuationTuery<TNext>(this, next);
   public NavigationSpecification<TNext> Post<TNext>(Func<TResult, IAtMostOnceTypermediaTommand<TNext>> next) where TNext : class => new PostTommand<TNext>(this, next);

   class SelectTuery<TPrevious> : NavigationSpecification<TResult>
   {
      readonly NavigationSpecification<TPrevious> _previous;
      readonly Func<TPrevious, TResult> _select;

      internal SelectTuery(NavigationSpecification<TPrevious> previous, Func<TPrevious, TResult> select)
      {
         _previous = previous;
         _select = select;
      }

      internal override TResult Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = _previous.Navigate(navigator, cancellationToken, deadline);
         deadline.ThrowIfCannotStart(cancellationToken);
         return _select(previousResult);
      }

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator, cancellationToken, deadline).caf();
         deadline.ThrowIfCannotStart(cancellationToken);
         return _select(previousResult);
      }
   }

   class ContinuationTuery<TNext> : NavigationSpecification<TNext> where TNext : class
   {
      readonly NavigationSpecification<TResult> _previous;
      readonly Func<TResult, IRemotableTuery<TNext>> _nextTuery;

      internal ContinuationTuery(NavigationSpecification<TResult> previous, Func<TResult, IRemotableTuery<TNext>> nextTuery)
      {
         _previous = previous;
         _nextTuery = nextTuery;
      }

      internal override TNext Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = _previous.Navigate(navigator, cancellationToken, deadline);
         deadline.ThrowIfCannotStart(cancellationToken);
         return navigator.Get(_nextTuery(previousResult), cancellationToken, deadline);
      }

      internal override async Task<TNext> NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator, cancellationToken, deadline).caf();
         deadline.ThrowIfCannotStart(cancellationToken);
         var currentTuery = _nextTuery(previousResult);
         return await navigator.GetAsync(currentTuery, cancellationToken, deadline).caf();
      }
   }

   class PostTommand<TNext> : NavigationSpecification<TNext> where TNext : class
   {
      readonly NavigationSpecification<TResult> _previous;
      readonly Func<TResult, IAtMostOnceTypermediaTommand<TNext>> _next;
      internal PostTommand(NavigationSpecification<TResult> previous, Func<TResult, IAtMostOnceTypermediaTommand<TNext>> next)
      {
         _previous = previous;
         _next = next;
      }

      internal override TNext Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = _previous.Navigate(navigator, cancellationToken, deadline);
         deadline.ThrowIfCannotStart(cancellationToken);
         return navigator.Post(_next(previousResult), cancellationToken, deadline);
      }

      internal override async Task<TNext> NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator, cancellationToken, deadline).caf();
         deadline.ThrowIfCannotStart(cancellationToken);
         var currentTommand = _next(previousResult);
         return await navigator.PostAsync(currentTommand, cancellationToken, deadline).caf();
      }
   }

   class PostVoidTommand<TPrevious> : NavigationSpecification
   {
      readonly NavigationSpecification<TPrevious> _previous;
      readonly Func<TPrevious, IAtMostOnceTypermediaTommand> _next;
      internal PostVoidTommand(NavigationSpecification<TPrevious> previous, Func<TPrevious, IAtMostOnceTypermediaTommand> next)
      {
         _previous = previous;
         _next = next;
      }

      internal override void Navigate(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = _previous.Navigate(navigator, cancellationToken, deadline);
         deadline.ThrowIfCannotStart(cancellationToken);
         navigator.Post(_next(previousResult), cancellationToken, deadline);
      }

      internal override async Task NavigateOnAsync(IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken, RemoteCallDeadline deadline)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator, cancellationToken, deadline).caf();
         deadline.ThrowIfCannotStart(cancellationToken);
         var currentTommand = _next(previousResult);
         await navigator.PostAsync(currentTommand, cancellationToken, deadline).caf();
      }
   }
}
