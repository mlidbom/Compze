using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

abstract partial class TeventObserverRegistration
{
   ///<summary>An observer called once for each tevent its subscription matches: each observation holds one tevent.</summary>
   sealed class PerTevent : TeventObserverRegistration
   {
      readonly Func<IPublisherTevent<ITevent>, IScopeResolver, Task> _observeAsync;

      internal PerTevent(Type subscribedTeventType, IReadOnlyList<Type> dependencies, Func<IPublisherTevent<ITevent>, IScopeResolver, Task> observeAsync) : base(subscribedTeventType, dependencies) =>
         _observeAsync = observeAsync;

      internal override IEnumerable<IReadOnlyList<IPublisherTevent<ITevent>>> GetObservations(IReadOnlyList<IPublisherTevent<ITevent>> committedTevents) =>
         GetMatchingTevents(committedTevents).Select(IReadOnlyList<IPublisherTevent<ITevent>> (it) => [it]);

      internal override Task ObserveAsync(IReadOnlyList<IPublisherTevent<ITevent>> observation, IScopeResolver scope) => _observeAsync(observation.Single(), scope);
   }
}
