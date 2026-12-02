using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

#pragma warning disable CA1068 // The caller's token precedes the optional deadline on every navigation entry point.
public static class NavigationSpecificationTessageExtensions
{
   public static NavigationSpecification Post(this IAtMostOnceTypermediaTommand tommand) => NavigationSpecification.Post(tommand);

   public static NavigationSpecification<TResult> Post<TResult>(this IAtMostOnceTypermediaTommand<TResult> typermediaTommand) where TResult : class => NavigationSpecification.Post(typermediaTommand);

   public static NavigationSpecification<TResult> Get<TResult>(this IRemotableTuery<TResult> tuery) where TResult : class => NavigationSpecification.Get(tuery);


   public static TResult PostOn<TResult>(this IAtMostOnceTypermediaTommand<TResult> typermediaTommand, IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) where TResult : class => NavigationSpecification.Post(typermediaTommand).NavigateOn(navigator, cancellationToken, deadline);

   public static TResult GetOn<TResult>(this IRemotableTuery<TResult> tuery, IRemotableTypermediaNavigator navigator, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) where TResult : class => NavigationSpecification.Get(tuery).NavigateOn(navigator, cancellationToken, deadline);

   extension(IRemotableTypermediaNavigator navigator)
   {
      public TResult Navigate<TResult>(NavigationSpecification<TResult> navigationSpecification, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) => navigationSpecification.NavigateOn(navigator, cancellationToken, deadline);
      public async Task<TResult> NavigateAsync<TResult>(NavigationSpecification<TResult> navigationSpecification, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) => await navigationSpecification.NavigateOnAsync(navigator, cancellationToken, deadline ?? RemoteCallDeadline.Default).caf();
      public void Navigate(NavigationSpecification navigationSpecification, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) => navigationSpecification.NavigateOn(navigator, cancellationToken, deadline);
      public async Task NavigateAsync(NavigationSpecification navigationSpecification, CancellationToken cancellationToken = default, RemoteCallDeadline? deadline = null) => await navigationSpecification.NavigateOnAsync(navigator, cancellationToken, deadline ?? RemoteCallDeadline.Default).caf();
   }
}
