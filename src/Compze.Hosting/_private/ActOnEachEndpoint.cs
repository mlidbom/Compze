using Compze.Tessaging.Endpoints;
using Compze.Threading.Tasks;

namespace Compze.Hosting._private;

///<summary>An act, such as a start, that an <see cref="EndpointHost"/> runs on each of its endpoints at once: once each endpoint's act has<br/>
/// ended, which of them failed, and with what.</summary>
sealed class ActOnEachEndpoint
{
   readonly string _act;
   readonly IReadOnlyList<(Endpoint Endpoint, Task Act)> _acts;

   ActOnEachEndpoint(string actName, IReadOnlyList<(Endpoint Endpoint, Task Act)> acts)
   {
      _act = actName;
      _acts = acts;
   }

   ///<summary>Runs <paramref name="act"/>, which <paramref name="actName"/> names, such as "start", on each of <paramref name="endpoints"/>, all at once.</summary>
   internal static ActOnEachEndpoint Run(string actName, IEnumerable<Endpoint> endpoints, Func<Endpoint, Task> act) =>
      new(actName, [..endpoints.Select(endpoint => (endpoint, act(endpoint)))]);

   ///<summary>Completes once each endpoint's act has ended, however it ended: it never throws.</summary>
   internal async Task EndAsync() => await Task.WhenAll(_acts.Select(it => it.Act)).caf(ConfigureAwaitOptions.SuppressThrowing);

   ///<summary>Whether each endpoint's act succeeded, once <see cref="EndAsync"/> has completed.</summary>
   internal bool Succeeded => _acts.All(it => it.Act.IsCompletedSuccessfully);

   ///<summary>The endpoints whose act succeeded, in their order, once <see cref="EndAsync"/> has completed.</summary>
   internal IReadOnlyList<Endpoint> EndpointsWhoseActSucceeded => [.._acts.Where(it => it.Act.IsCompletedSuccessfully).Select(it => it.Endpoint)];

   ///<summary>What each endpoint whose act failed failed with, in the order of the endpoints, once <see cref="EndAsync"/> has completed. An act<br/>
   /// that was cancelled failed with a <see cref="TaskCanceledException"/>.</summary>
   internal IReadOnlyList<FailedActOfAnEndpoint> Failures =>
   [
      .._acts.SelectMany(it => FailuresOf(it.Act).Select(failure => new FailedActOfAnEndpoint(it.Endpoint, _act, failure)))
   ];

   static IEnumerable<Exception> FailuresOf(Task act) => act.IsCanceled ? [new TaskCanceledException(act)] : act.Exception?.InnerExceptions ?? [];
}
