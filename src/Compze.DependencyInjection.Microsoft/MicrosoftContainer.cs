using Compze.Contracts;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;

namespace Compze.DependencyInjection.Microsoft;

public sealed class MicrosoftContainer : DependencyInjectionContainer, IRootResolver, IScopeFactory, IMicrosoftContainerInternals
{
   readonly ServiceProvider _serviceProvider;
   bool _isDisposed;

   ///<summary>Creates the container, whose <see cref="ServiceProvider"/> <paramref name="buildTheServiceProviderServing"/> builds,<br/>
   /// given the container to serve as the container's own services.</summary>
   internal MicrosoftContainer(IReadOnlyList<ComponentRegistration> registrations, Func<MicrosoftContainer, ServiceProvider> buildTheServiceProviderServing)
      : base(registrations) =>
      _serviceProvider = buildTheServiceProviderServing(this);

   protected override MicrosoftContainerBuilder CreateCloneContainerBuilder() => (MicrosoftContainerBuilder)base.CreateCloneContainerBuilder();

   public override MicrosoftContainerBuilder CreateChildContainerBuilder() => (MicrosoftContainerBuilder)base.CreateChildContainerBuilder();

   protected override object ResolveCore(Type serviceType)
   {
      Contract.State.NotDisposed(_isDisposed, this);
      return _serviceProvider.GetRequiredService(serviceType);
   }

   protected override IEnumerable<object> ResolveSetCore(Type serviceType)
   {
      Contract.State.NotDisposed(_isDisposed, this);
      // Component set members are always constructed via InstantiationSpec.RunFactoryMethod, which never returns null for a
      // class-constrained TService — Cast<object>() narrows MS DI's nullable-annotated IEnumerable<object?> back to that truth.
      return _serviceProvider.GetServices(serviceType).Cast<object>();
   }

   public IScope BeginScope()
   {
      Contract.State.NotDisposed(_isDisposed, this);

      var scope = _serviceProvider.CreateAsyncScope();
      var scopeResolver = scope.ServiceProvider.GetRequiredService<ScopeResolver>();

      return new Scope<AsyncServiceScope>(scopeResolver, scope, scope.ServiceProvider.GetRequiredService<DisposalRequirements>(), StopsThatPrecedeDisposal);
   }

   ///<summary>Microsoft DI runs a singleton factory on its root provider even when a scope asked for it. A transient<br/>
   /// belongs to whichever provider ran its factory.</summary>
   internal DisposalRequirements RequirementsOf(IServiceProvider provider) =>
      ReferenceEquals(provider, _serviceProvider.GetRequiredService<IServiceProvider>())
         ? DisposalRequirements
         : provider.GetRequiredService<DisposalRequirements>();

   IKeyedServiceProvider IMicrosoftContainerInternals.ServiceProvider => _serviceProvider;

   protected override void DisposeComponents()
   {
      _isDisposed = true;
      _serviceProvider.Dispose();
   }

   protected override async ValueTask DisposeComponentsAsync()
   {
      _isDisposed = true;
      await _serviceProvider.DisposeAsync().caf();
   }

   protected override ContainerBuilder CreateConcreteBuilder() => new MicrosoftContainerBuilder();
}
