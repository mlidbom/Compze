using Autofac;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DependencyInjection.Autofac;

public sealed class AutofacContainer : DependencyInjectionContainer, IRootResolver, IScopeFactory, IAutofacContainerInternals
{
   readonly IContainer _container;

   internal AutofacContainer(IContainer container, IReadOnlyList<ComponentRegistration> registrations, IComponentRegistrar sourceRegistrar)
      : base(registrations, sourceRegistrar) =>
      _container = container;

   protected override AutofacContainerBuilder CreateCloneContainerBuilder() => (AutofacContainerBuilder)base.CreateCloneContainerBuilder();

   public override AutofacContainerBuilder CreateChildContainerBuilder() => (AutofacContainerBuilder)base.CreateChildContainerBuilder();

   protected override object ResolveCore(Type serviceType) => _container.Resolve(serviceType);

   protected override IEnumerable<object> ResolveSetCore(Type serviceType) =>
      (IEnumerable<object>)_container.Resolve(typeof(IEnumerable<>).MakeGenericType(serviceType));

   public IScope BeginScope()
   {
      var lifetimeScope = _container.BeginLifetimeScope();
      var scopeResolver = lifetimeScope.Resolve<ScopeResolver>();
      return new Scope(scopeResolver, lifetimeScope);
   }

   IContainer IAutofacContainerInternals.Container => _container;

   public override void Dispose() => _container.Dispose();

   public override async ValueTask DisposeAsync()
   {
      //bug: Autofac's disposer stops at the first component whose disposal throws, leaving undisposed every component created
      //   before it, Dispose and DisposeAsync alike. MicrosoftContainer disposes them all, then throws every failure. So with
      //   Autofac alone, one component that fails to dispose leaks the rest of the container. Seen 2026-12-05 in
      //   Autofac.Core.Disposer.DisposeAsync (Autofac 8.3.0), and in an endpoint whose transport server failed to dispose:
      //   Autofac left the server's request handler map undisposed, where Microsoft DI disposed it.
      await _container.DisposeAsync().caf();
   }

   protected override ContainerBuilder CreateConcreteBuilder(IComponentRegistrar registrar) => new AutofacContainerBuilder(registrar);

   sealed class Scope(IScopeResolver scopeResolver, ILifetimeScope lifetimeScope) : IScope
   {
      readonly ILifetimeScope _lifetimeScope = lifetimeScope;
      public IScopeResolver Resolver { get; } = scopeResolver;

      public void Dispose() => _lifetimeScope.Dispose();
   }
}
