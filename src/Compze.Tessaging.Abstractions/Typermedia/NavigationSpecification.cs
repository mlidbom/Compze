using Compze.Threading.Tasks;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Typermedia._internal;

namespace Compze.Tessaging.Typermedia;

///<summary>A whole typermedia navigation as one value, step by step: the tuery or tommand it starts at, and each step after<br/>
/// that, built from the result of the step before. This one ends posting a tommand that returns nothing;<br/>
/// <see cref="NavigationSpecification{TResult}"/> ends with a result. The static members start one.</summary>
///<remarks>It runs nothing until it is navigated, on a navigator of Compze.Tessaging's, with its <c>NavigateOn</c> or the<br/>
/// navigator's <c>Navigate</c> and <c>NavigateAsync</c>, and can be navigated as often as needed. So a subsystem can publish its<br/>
/// common navigations in its tapi, the assembly of its tessages and the values they carry that its clients compile against,<br/>
/// which needs only this package. Its clients navigate them as they are or extend them with more steps.</remarks>
public abstract class NavigationSpecification
{
   ///<summary>A navigation that posts <paramref name="tommand"/>, which returns nothing, and ends there.</summary>
   public static NavigationSpecification Post(IAtMostOnceTypermediaTommand tommand) => new VoidTommand(tommand);

   ///<summary>A navigation that starts by getting the result of <paramref name="tuery"/>: the step the next one builds on.</summary>
   public static NavigationSpecification<TResult> Get<TResult>(IRemotableTuery<TResult> tuery) where TResult : class => new StartTuery<TResult>(tuery);

   ///<summary>A navigation that starts by posting <paramref name="typermediaTommand"/>, whose result the next step builds on.</summary>
   public static NavigationSpecification<TResult> Post<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand) where TResult : class => new StartTommand<TResult>(typermediaTommand);

   ///<summary>Walks the steps synchronously, on the calling thread, <paramref name="navigation"/> making each step's call.</summary>
   internal abstract void Navigate(IOngoingNavigation navigation);

   ///<summary>Walks the steps, <paramref name="navigation"/> making each step's call.</summary>
   internal abstract Task NavigateAsync(IOngoingNavigation navigation);

   class StartTuery<TResult> : NavigationSpecification<TResult> where TResult : class
   {
      readonly IRemotableTuery<TResult> _start;

      internal StartTuery(IRemotableTuery<TResult> start) => _start = start;

      internal override TResult Navigate(IOngoingNavigation navigation) => navigation.Get(_start);

      internal override async Task<TResult> NavigateAsync(IOngoingNavigation navigation) => await navigation.GetAsync(_start).caf();
   }

   class StartTommand<TResult> : NavigationSpecification<TResult> where TResult : class
   {
      readonly IAtMostOnceTypermediaTommand<TResult> _start;

      internal StartTommand(IAtMostOnceTypermediaTommand<TResult> start) => _start = start;

      internal override TResult Navigate(IOngoingNavigation navigation) => navigation.Post(_start);

      internal override async Task<TResult> NavigateAsync(IOngoingNavigation navigation) => await navigation.PostAsync(_start).caf();
   }

   class VoidTommand(IAtMostOnceTypermediaTommand tommand) : NavigationSpecification
   {
      readonly IAtMostOnceTypermediaTommand _tommand = tommand;

      internal override void Navigate(IOngoingNavigation navigation) => navigation.Post(_tommand);

      internal override async Task NavigateAsync(IOngoingNavigation navigation) => await navigation.PostAsync(_tommand).caf();
   }
}

///<summary>A whole typermedia navigation as one value, step by step, that ends with a <typeparamref name="TResult"/>: the tuery<br/>
/// or tommand it starts at, and each step after that, built from the result of the step before. <see cref="NavigationSpecification"/>'s<br/>
/// static members start one, and this one's members add a step.</summary>
///<remarks>It runs nothing until it is navigated, on a navigator of Compze.Tessaging's, with its <c>NavigateOn</c> or the<br/>
/// navigator's <c>Navigate</c> and <c>NavigateAsync</c>, and can be navigated as often as needed. So a subsystem can publish its<br/>
/// common navigations in its tapi, the assembly of its tessages and the values they carry that its clients compile against,<br/>
/// which needs only this package. Its clients navigate them as they are or extend them with more steps.</remarks>
public abstract class NavigationSpecification<TResult>
{
   ///<summary>Walks the steps synchronously, on the calling thread, <paramref name="navigation"/> making each step's call, and<br/>
   /// returns the last step's result.</summary>
   internal abstract TResult Navigate(IOngoingNavigation navigation);

   ///<summary>Walks the steps, <paramref name="navigation"/> making each step's call, and returns the last step's result.</summary>
   internal abstract Task<TResult> NavigateAsync(IOngoingNavigation navigation);

   ///<summary>Adds a step that takes what the navigation is after from the result of the step before, with no call.</summary>
   public NavigationSpecification<TNext> Select<TNext>(Func<TResult, TNext> select) => new NavigationSpecification<TNext>.SelectTuery<TResult>(this, select);

   ///<summary>Adds a last step that posts the tommand <paramref name="next"/> builds from the result of the step before, a tommand<br/>
   /// that returns nothing.</summary>
   public NavigationSpecification Post(Func<TResult, IAtMostOnceTypermediaTommand> next) => new PostVoidTommand<TResult>(this, next);

   ///<summary>Adds a step that gets the result of the tuery <paramref name="next"/> builds from the result of the step before:<br/>
   /// following a link.</summary>
   public NavigationSpecification<TNext> Get<TNext>(Func<TResult, IRemotableTuery<TNext>> next) where TNext : class => new ContinuationTuery<TNext>(this, next);

   ///<summary>Adds a step that posts the tommand <paramref name="next"/> builds from the result of the step before, and has its<br/>
   /// result: submitting a form.</summary>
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

      internal override TResult Navigate(IOngoingNavigation navigation)
      {
         var previousResult = _previous.Navigate(navigation);
         navigation.ThrowIfTheNextStepCannotStart();
         return _select(previousResult);
      }

      internal override async Task<TResult> NavigateAsync(IOngoingNavigation navigation)
      {
         var previousResult = await _previous.NavigateAsync(navigation).caf();
         navigation.ThrowIfTheNextStepCannotStart();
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

      internal override TNext Navigate(IOngoingNavigation navigation)
      {
         var previousResult = _previous.Navigate(navigation);
         navigation.ThrowIfTheNextStepCannotStart();
         return navigation.Get(_nextTuery(previousResult));
      }

      internal override async Task<TNext> NavigateAsync(IOngoingNavigation navigation)
      {
         var previousResult = await _previous.NavigateAsync(navigation).caf();
         navigation.ThrowIfTheNextStepCannotStart();
         var currentTuery = _nextTuery(previousResult);
         return await navigation.GetAsync(currentTuery).caf();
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

      internal override TNext Navigate(IOngoingNavigation navigation)
      {
         var previousResult = _previous.Navigate(navigation);
         navigation.ThrowIfTheNextStepCannotStart();
         return navigation.Post(_next(previousResult));
      }

      internal override async Task<TNext> NavigateAsync(IOngoingNavigation navigation)
      {
         var previousResult = await _previous.NavigateAsync(navigation).caf();
         navigation.ThrowIfTheNextStepCannotStart();
         var currentTommand = _next(previousResult);
         return await navigation.PostAsync(currentTommand).caf();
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

      internal override void Navigate(IOngoingNavigation navigation)
      {
         var previousResult = _previous.Navigate(navigation);
         navigation.ThrowIfTheNextStepCannotStart();
         navigation.Post(_next(previousResult));
      }

      internal override async Task NavigateAsync(IOngoingNavigation navigation)
      {
         var previousResult = await _previous.NavigateAsync(navigation).caf();
         navigation.ThrowIfTheNextStepCannotStart();
         var currentTommand = _next(previousResult);
         await navigation.PostAsync(currentTommand).caf();
      }
   }
}
