using Compze.DependencyInjection.Abstractions;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>What one registered handler or observer takes as parameters that the container must supply. The handler fails every time it<br/>
/// runs if the container can't supply one of them.</summary>
sealed class HandlerDependencies
{
   readonly string _handlerDescription;
   readonly IReadOnlyList<Type> _serviceTypes;

   ///<param name="handlerDescription">What the handler handles, as an error names it: "the handler of the tuery MyApp.GetAccountTuery".</param>
   ///<param name="serviceTypes">The service types its parameters ask for: <see cref="BoundHandler{TDelegate}.Dependencies"/>.</param>
   internal HandlerDependencies(string handlerDescription, IReadOnlyList<Type> serviceTypes)
   {
      _handlerDescription = handlerDescription;
      _serviceTypes = serviceTypes;
   }

   ///<summary>One line for each service that <paramref name="container"/> would need to supply for the handler to run, and can't: one the<br/>
   /// handler takes, or one that a component it takes depends on, directly or through others.</summary>
   internal IEnumerable<string> DescribeMissingServices(IDependencyInjectionContainer container) =>
      _serviceTypes.Distinct()
                   .SelectMany(serviceType => serviceType == typeof(IUnitOfWorkResolver)
                                                 ? [$"It takes an {nameof(IUnitOfWorkResolver)}, but runs outside any unit of work. It can take an {nameof(IScopeResolver)}."]
                                                 : container.FindMissingServices(serviceType).Select(it => it.ToString()))
                   .Select(missingService => $"{_handlerDescription}: {missingService}");
}
