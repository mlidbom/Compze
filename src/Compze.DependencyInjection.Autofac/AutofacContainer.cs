using Autofac;
using Compze.DependencyInjection._internal;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;

namespace Compze.DependencyInjection.Autofac;

public sealed class AutofacContainer : DependencyInjectionContainer, IRootResolver, IScopeFactory, IAutofacContainerInternals
{
   readonly IContainer _container;

   internal AutofacContainer(IContainer container, IReadOnlyList<ComponentRegistration> registrations)
      : base(registrations)
   {
      _container = container;
      DisposalRequirements = container.Resolve<DisposalRequirements>();
   }

   protected override AutofacContainerBuilder CreateCloneContainerBuilder() => (AutofacContainerBuilder)base.CreateCloneContainerBuilder();

   public override AutofacContainerBuilder CreateChildContainerBuilder() => (AutofacContainerBuilder)base.CreateChildContainerBuilder();

   protected override object ResolveCore(Type serviceType) => _container.Resolve(serviceType);

   protected override IEnumerable<object> ResolveSetCore(Type serviceType) =>
      (IEnumerable<object>)_container.Resolve(typeof(IEnumerable<>).MakeGenericType(serviceType));

   public IScope BeginScope()
   {
      var lifetimeScope = _container.BeginLifetimeScope();
      var scopeResolver = lifetimeScope.Resolve<ScopeResolver>();
      return new Scope<ILifetimeScope>(scopeResolver, lifetimeScope, lifetimeScope.Resolve<DisposalRequirements>(), StopsThatPrecedeDisposal);
   }

   IContainer IAutofacContainerInternals.Container => _container;

   protected override void DisposeComponents() => _container.Dispose();

   protected override async ValueTask DisposeComponentsAsync() => await _container.DisposeAsync().caf();

   protected override ContainerBuilder CreateConcreteBuilder() => new AutofacContainerBuilder();
}
