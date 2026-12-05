using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Autofac.Extensions.Hosting;
using Compze.DependencyInjection.Microsoft;
using Compze.DependencyInjection.Microsoft.Extensions.Hosting;
using Compze.xUnitMatrix;
using Microsoft.Extensions.Hosting;

namespace Compze.DependencyInjection.Specifications.Infrastructure;

static class DependencyInjectionContainerFactory
{
   static DIContainer CurrentDIContainer => (DIContainer)MatrixCombination.Current.DimensionValues[0];

   public static IContainerBuilder CreateContainerBuilder() =>
      CurrentDIContainer switch
      {
         DIContainer.Microsoft => new MicrosoftContainerBuilder(),
         DIContainer.Autofac   => new AutofacContainerBuilder(),
         _                     => throw new ArgumentOutOfRangeException()
      };

   ///<summary>Registers <paramref name="builder"/>'s container's own <see cref="Compze.DependencyInjection.Extensions.Hosting.IChildContainerHostIntegration"/>.</summary>
   public static void RegisterChildContainerHostIntegration(IContainerBuilder builder)
   {
      switch(builder)
      {
         case MicrosoftContainerBuilder:
            MicrosoftChildContainerHostIntegration.RegisterWith(builder.Registrar);
            break;
         case AutofacContainerBuilder:
            AutofacChildContainerHostIntegration.RegisterWith(builder.Registrar);
            break;
         default:
            throw new ArgumentOutOfRangeException(nameof(builder));
      }
   }

   public static void UseAsServiceProviderFor(IContainerBuilder builder, IHostBuilder hostBuilder)
   {
      switch(builder)
      {
         case MicrosoftContainerBuilder microsoftBuilder:
            hostBuilder.UseServiceProviderFactory(new MicrosoftServiceProviderFactory(microsoftBuilder));
            break;
         case AutofacContainerBuilder autofacBuilder:
            hostBuilder.UseServiceProviderFactory(new CompzeAutofacServiceProviderFactory(autofacBuilder));
            break;
         default:
            throw new ArgumentOutOfRangeException(nameof(builder));
      }
   }
}
