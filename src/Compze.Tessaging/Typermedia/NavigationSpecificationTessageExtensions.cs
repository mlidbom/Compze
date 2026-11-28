using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

public static class NavigationSpecificationTessageExtensions
{
   public static NavigationSpecification Post(this IAtMostOnceTypermediaTommand tommand) => NavigationSpecification.Post(tommand);

   public static NavigationSpecification<TResult> Post<TResult>(this IAtMostOnceTypermediaTommand<TResult> typermediaTommand) => NavigationSpecification.Post(typermediaTommand);

   public static NavigationSpecification<TResult> Get<TResult>(this IRemotableTuery<TResult> tuery) => NavigationSpecification.Get(tuery);


   public static TResult PostOn<TResult>(this IAtMostOnceTypermediaTommand<TResult> typermediaTommand, IRemotableTypermediaNavigator navigator) => NavigationSpecification.Post(typermediaTommand).NavigateOn(navigator);

   public static TResult GetOn<TResult>(this IRemotableTuery<TResult> tuery, IRemotableTypermediaNavigator navigator) => NavigationSpecification.Get(tuery).NavigateOn(navigator);

   extension(IRemotableTypermediaNavigator navigator)
   {
      public TResult Navigate<TResult>(NavigationSpecification<TResult> navigationSpecification) => navigationSpecification.NavigateOn(navigator);
      public async Task<TResult> NavigateAsync<TResult>(NavigationSpecification<TResult> navigationSpecification) => await navigationSpecification.NavigateOnAsync(navigator).caf();
      public void Navigate(NavigationSpecification navigationSpecification) => navigationSpecification.NavigateOn(navigator);
      public async Task NavigateAsync(NavigationSpecification navigationSpecification) => await navigationSpecification.NavigateOnAsync(navigator).caf();
   }
}
