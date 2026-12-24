using Compze.Internals.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Underscore;

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>Endpoints that a specification starts, stops and starts again on the same databases, each time in a host of its own.</summary>
public abstract class RestartedHostSpecification : UniversalTestBase
{
   TestingEndpointHost? _host;

   protected IDependencyInjectionContainer RootContainer { get; } = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                           ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                                                                           .Build();

   ///<summary>The host built last, unless <see cref="StopHostAsync"/> has stopped it.</summary>
   protected TestingEndpointHost Host => _host._assert().NotNull();

   ///<summary>Stops the host built before, if it runs, and builds the next, on clones of <paramref name="rootContainer"/>, or of<br/>
   /// <see cref="RootContainer"/> unless given.</summary>
   protected async Task<TestingEndpointHost> BuildNextHostAsync(IDependencyInjectionContainer? rootContainer = null)
   {
      await StopHostAsync();
      return _host = MatrixEndpointHost.Create(rootContainer ?? RootContainer);
   }

   ///<summary>Stops the endpoints that run, whatever they still have to deliver and handle.</summary>
   protected async Task StopHostAsync()
   {
      if(_host is not {} host) return;
      _host = null;
      await host.DisposeWithoutAwaitingTessagesInFlightAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      try
      {
         await StopHostAsync();
      }
      finally
      {
         await RootContainer.DisposeAsync();
      }
   }
}
