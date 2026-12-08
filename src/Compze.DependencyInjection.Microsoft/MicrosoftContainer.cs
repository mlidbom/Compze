using Compze.Contracts;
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

      //todo:urgent: blocks on DisposeAsync. Decided 2026-11-14: a synchronous Dispose throws here instead, as
      //   dev_docs/TODO/container-disposal-of-async-only-components.md says (Magnus, 2026-11-24).
#pragma warning disable VSTHRD002 // A synchronous Dispose of a component that is only asynchronously disposable.
      return new Scope(scopeResolver, () => scope.DisposeAsync().AsTask().GetAwaiter().GetResult());
#pragma warning restore VSTHRD002
   }

   IKeyedServiceProvider IMicrosoftContainerInternals.ServiceProvider => _serviceProvider;

   protected override void DisposeComponents()
   {
      _isDisposed = true;
      //todo:urgent: blocks on DisposeAsync. Decided 2026-11-14: a synchronous Dispose throws here instead, as
      //   dev_docs/TODO/container-disposal-of-async-only-components.md says (Magnus, 2026-11-24).
#pragma warning disable VSTHRD002 // A synchronous Dispose of a component that is only asynchronously disposable.
      _serviceProvider.DisposeAsync().AsTask().GetAwaiter().GetResult();
#pragma warning restore VSTHRD002
   }

   protected override async ValueTask DisposeComponentsAsync()
   {
      _isDisposed = true;
      await _serviceProvider.DisposeAsync().caf();
   }

   protected override ContainerBuilder CreateConcreteBuilder() => new MicrosoftContainerBuilder();

   sealed class Scope(IScopeResolver scopeResolver, Action onDispose) : IScope
   {
      readonly Action _onDispose = onDispose;
      public IScopeResolver Resolver { get; } = scopeResolver;

      public void Dispose() => _onDispose();
   }
}
