using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Autofac;
using Compze.DependencyInjection.Microsoft;
using Compze.Tests.Infrastructure.Matrix;
using Compze.xUnitMatrix;

namespace Compze.UnitOfWork.Specifications.Infrastructure;

static class DependencyInjectionContainerFactory
{
   static DIContainer CurrentDIContainer => (DIContainer)MatrixCombination.Current.DimensionValues[0];

   ///<summary>A builder of the container that the current <see cref="DependencyInjectionContainerMatrixAttribute"/> combination names.</summary>
   public static IContainerBuilder CreateContainerBuilder() =>
      CurrentDIContainer switch
      {
         DIContainer.Microsoft => new MicrosoftContainerBuilder(),
         DIContainer.Autofac   => new AutofacContainerBuilder(),
         _                     => throw new ArgumentOutOfRangeException()
      };
}
