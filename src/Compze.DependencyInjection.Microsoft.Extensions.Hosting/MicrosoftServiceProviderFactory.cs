using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Extensions.Hosting._internal;
using Compze.DependencyInjection.Microsoft.Extensions.Hosting._private.SystemBX;
using Compze.DependencyInjection.Microsoft.Extensions.Hosting._private.SystemBX.LinqBX;
using Compze.Underscore;
using Microsoft.Extensions.DependencyInjection;

namespace Compze.DependencyInjection.Microsoft.Extensions.Hosting;

public class MicrosoftServiceProviderFactory(MicrosoftContainerBuilder compzeBuilder, ContainerOptions? options = null) : IServiceProviderFactory<IServiceCollection>
{
   readonly MicrosoftContainerBuilder _compzeBuilder = compzeBuilder;
   readonly ContainerOptions _options = options ?? ContainerOptions.Default;

   public IServiceCollection CreateBuilder(IServiceCollection services) =>
      _compzeBuilder.CastTo<IMicrosoftBuilderInternals>()
                    .ServiceCollection
                    ._mutate(it => services.ForEach(it.Add));

   ///<summary>Builds the container, and returns the service provider the host is to use: it serves the container's services, and<br/>
   /// disposing it disposes the container, which first stops what needs the container to stop, such as Compze.Tessaging's engine.</summary>
   public IServiceProvider CreateServiceProvider(IServiceCollection services)
   {
      var container = _compzeBuilder.Build(_options);
      return new ServiceProviderDisposedThroughItsContainer(container.CastTo<IMicrosoftContainerInternals>().ServiceProvider, container);
   }
}
