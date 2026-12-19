using Autofac;
using Autofac.Extensions.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Extensions.Hosting._internal;
using Compze.DependencyInjection.Autofac.Extensions.Hosting._private.SystemBX;
using Compze.Underscore;
using Microsoft.Extensions.DependencyInjection;

namespace Compze.DependencyInjection.Autofac.Extensions.Hosting;

public class CompzeAutofacServiceProviderFactory(AutofacContainerBuilder builder, ContainerOptions? options = null) : IServiceProviderFactory<global::Autofac.ContainerBuilder>
{
   readonly AutofacContainerBuilder _builder = builder;
   readonly ContainerOptions _options = options ?? ContainerOptions.Default;

   public global::Autofac.ContainerBuilder CreateBuilder(IServiceCollection services) =>
      //bug: Autofac, not Compze, owns the services Populate registers, so their disposal still stops at the first of them whose
      //   disposal throws, and leaves undisposed every component created before it, Compze's own included. The container of
      //   MicrosoftServiceProviderFactory disposes them all, and then throws every failure. Compze disposes only what it registers
      //   itself, through the Autofac adapter's ComponentDisposal. Fixing it means registering the services through Compze's
      //   disposal rather than through Populate. (Found 2026-12-05.)
      _builder.CastTo<IAutofacBuilderInternals>()
              .ContainerBuilder
              ._mutate(it => it.Populate(services));

   ///<summary>Builds the container, and returns the service provider the host is to use: it serves the container's services, and<br/>
   /// disposing it disposes the container, which first stops what needs the container to stop, such as Compze.Tessaging's engine.</summary>
   public IServiceProvider CreateServiceProvider(global::Autofac.ContainerBuilder containerBuilder)
   {
      var container = _builder.Build(_options);
      //The AutofacServiceProvider that Populate registers, in CreateBuilder: externally owned, as the container disposes its lifetime scope.
      var autofacServiceProvider = container.CastTo<IAutofacContainerInternals>().Container.Resolve<IKeyedServiceProvider>();
      return new ServiceProviderDisposedThroughItsContainer(autofacServiceProvider, container);
   }
}
