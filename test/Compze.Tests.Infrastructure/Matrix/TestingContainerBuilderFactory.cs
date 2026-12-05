using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Autofac.Extensions.Hosting;
using Compze.DependencyInjection.Microsoft;
using Compze.DependencyInjection.Microsoft.Extensions.Hosting;
using Compze.Underscore;

namespace Compze.Tests.Infrastructure.Matrix;

public static class TestingContainerBuilderFactory
{
   ///<summary>Creates the selected container builder with its matching child-container integration for transport servers.</summary>
   public static IContainerBuilder CreateTestingContainerBuilder(this DIContainer @this) =>
      @this switch
      {
         DIContainer.Microsoft => new MicrosoftContainerBuilder()._mutate(it => MicrosoftChildContainerHostIntegration.RegisterWith(it.Registrar)),
         DIContainer.Autofac   => new AutofacContainerBuilder()._mutate(it => AutofacChildContainerHostIntegration.RegisterWith(it.Registrar)),
         _                     => throw new ArgumentOutOfRangeException()
      };
}
