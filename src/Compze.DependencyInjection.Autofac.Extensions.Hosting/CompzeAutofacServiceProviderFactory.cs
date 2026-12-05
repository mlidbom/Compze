using Autofac.Extensions.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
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

   public IServiceProvider CreateServiceProvider(global::Autofac.ContainerBuilder containerBuilder) =>
      _builder.Build(_options)
              .CastTo<IAutofacContainerInternals>()
              ._(it => new AutofacServiceProvider(it.Container));
}
