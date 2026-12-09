using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Microsoft;
using System.Diagnostics;

namespace Compze.Tests.Infrastructure.Matrix;

public static class TestingContainerBuilderFactory
{
   ///<summary>Creates the selected container's builder.</summary>
   public static IContainerBuilder CreateTestingContainerBuilder(this DIContainer @this) =>
      @this switch
      {
         DIContainer.Microsoft => new MicrosoftContainerBuilder(),
         DIContainer.Autofac   => new AutofacContainerBuilder(),
         _                     => throw new UnreachableException($"{@this} is not a {nameof(DIContainer)}.")
      };
}
