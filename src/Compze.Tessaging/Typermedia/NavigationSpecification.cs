using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

public abstract class NavigationSpecification
{
   ///<summary>A navigation that posts <paramref name="tommand"/>, which returns nothing, and ends there.</summary>
   public static NavigationSpecification Post(IAtMostOnceTypermediaTommand tommand) => new VoidTommand(tommand);

   ///<summary>A navigation that starts by getting the result of <paramref name="tuery"/>: the step the next one builds on.</summary>
   public static NavigationSpecification<TResult> Get<TResult>(IRemotableTuery<TResult> tuery) => NavigationSpecification<TResult>.Get(tuery);

   ///<summary>A navigation that starts by posting <paramref name="typermediaTommand"/>, whose result the next step builds on.</summary>
   public static NavigationSpecification<TResult> Post<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand) => NavigationSpecification<TResult>.Post(typermediaTommand);

   public void NavigateOn(IRemotableTypermediaNavigator navigator)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      NavigateOnAsync(navigator).WaitUnwrappingException();
   }
   internal abstract Task NavigateOnAsync(IRemotableTypermediaNavigator navigator);

   class VoidTommand(IAtMostOnceTypermediaTommand tommand) : NavigationSpecification
   {
      readonly IAtMostOnceTypermediaTommand _tommand = tommand;

      internal override async Task NavigateOnAsync(IRemotableTypermediaNavigator navigator) => await navigator.PostAsync(_tommand).caf();
   }
}

public abstract class NavigationSpecification<TResult>
{
   public TResult NavigateOn(IRemotableTypermediaNavigator navigator)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through ResultUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      return NavigateOnAsync(navigator).ResultUnwrappingException();
   }
   internal abstract Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator);

   public NavigationSpecification<TNext> Select<TNext>(Func<TResult, TNext> select) => new NavigationSpecification<TNext>.SelectTuery<TResult>(this, select);

   public NavigationSpecification Post(Func<TResult, IAtMostOnceTypermediaTommand> next) => new PostVoidTommand<TResult>(this, next);
   public NavigationSpecification<TNext> Get<TNext>(Func<TResult, IRemotableTuery<TNext>> next) => new NavigationSpecification<TNext>.ContinuationTuery<TResult>(this, next);
   public NavigationSpecification<TNext> Post<TNext>(Func<TResult, IAtMostOnceTypermediaTommand<TNext>> next) => new NavigationSpecification<TNext>.PostTommand<TResult>(this, next);

   internal static NavigationSpecification<TResult> Get(IRemotableTuery<TResult> tuery) => new StartTuery(tuery);
   internal static NavigationSpecification<TResult> Post(IAtMostOnceTypermediaTommand<TResult> typermediaTommand) => new StartTommand(typermediaTommand);

   class SelectTuery<TPrevious> : NavigationSpecification<TResult>
   {
      readonly NavigationSpecification<TPrevious> _previous;
      readonly Func<TPrevious, TResult> _select;

      internal SelectTuery(NavigationSpecification<TPrevious> previous, Func<TPrevious, TResult> select)
      {
         _previous = previous;
         _select = select;
      }

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator).caf();
         return _select(previousResult);
      }
   }

   class StartTuery : NavigationSpecification<TResult>
   {
      readonly IRemotableTuery<TResult> _start;

      internal StartTuery(IRemotableTuery<TResult> start) => _start = start;

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator) => await navigator.GetAsync(_start).caf();
   }

   class StartTommand : NavigationSpecification<TResult>
   {
      readonly IAtMostOnceTypermediaTommand<TResult> _start;

      internal StartTommand(IAtMostOnceTypermediaTommand<TResult> start) => _start = start;

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator) => await navigator.PostAsync(_start).caf();
   }

   class ContinuationTuery<TPrevious> : NavigationSpecification<TResult>
   {
      readonly NavigationSpecification<TPrevious> _previous;
      readonly Func<TPrevious, IRemotableTuery<TResult>> _nextTuery;

      internal ContinuationTuery(NavigationSpecification<TPrevious> previous, Func<TPrevious, IRemotableTuery<TResult>> nextTuery)
      {
         _previous = previous;
         _nextTuery = nextTuery;
      }

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator).caf();
         var currentTuery = _nextTuery(previousResult);
         return await navigator.GetAsync(currentTuery).caf();
      }
   }

   class PostTommand<TPrevious> : NavigationSpecification<TResult>
   {
      readonly NavigationSpecification<TPrevious> _previous;
      readonly Func<TPrevious, IAtMostOnceTypermediaTommand<TResult>> _next;
      internal PostTommand(NavigationSpecification<TPrevious> previous, Func<TPrevious, IAtMostOnceTypermediaTommand<TResult>> next)
      {
         _previous = previous;
         _next = next;
      }

      internal override async Task<TResult> NavigateOnAsync(IRemotableTypermediaNavigator navigator)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator).caf();
         var currentTommand = _next(previousResult);
         return await navigator.PostAsync(currentTommand).caf();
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

      internal override async Task NavigateOnAsync(IRemotableTypermediaNavigator navigator)
      {
         var previousResult = await _previous.NavigateOnAsync(navigator).caf();
         var currentTommand = _next(previousResult);
         await navigator.PostAsync(currentTommand).caf();
      }
   }
}
