using Compze.DependencyInjection;
using Compze.Hosting;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.SystemBX;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

///<summary>An exactly-once endpoint runs in a container of its own that holds the test databases, rather than in a clone of a root that<br/>
/// holds them, as their packages say, and is then disposed: its container's disposal disposes the test databases, which closes the session of<br/>
/// the endpoint's process lock before the endpoint releases the lock, last.</summary>
public class When_an_exactly_once_endpoint_whose_own_container_holds_the_test_databases_is_disposed : UniversalTestBase
{
   readonly IEndpointHost _host;
   Exception? _disposalException;

   public When_an_exactly_once_endpoint_whose_own_container_holds_the_test_databases_is_disposed()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder()._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded()),
                                             new MatrixEndpointEnvironment());
      _host.RegisterEndpoint(new DatabaseOwningEndpoint());
   }

   sealed class DatabaseOwningEndpoint : ExactlyOnceEndpointDeclaration<DatabaseOwningEndpoint>, IEndpointIdentity
   {
      public static string Name => "HoldingTheTestDatabases";
      public static EndpointId Id { get; } = new(Guid.Parse("AF8FE586-8349-4449-9A41-23C3815A3D52"));
   }

   ///<summary>The current test's transport protocol, serializer and domain database.</summary>
   sealed class MatrixEndpointEnvironment : IEndpointEnvironment
   {
      public void Configure(EndpointBuilder endpointBuilder)
      {
         endpointBuilder.ConfigureTransport(registrar => registrar.RegisterMatrixEndpointTransport());
      }

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigurePersistence(registrar => registrar.RegisterMatrixEndpointPersistence(endpointBuilder.Configuration.Id.ToString()));
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      _disposalException = await _host.DisposeAndCaptureFailureAsync();
   }

   [PCT] public void the_disposal_fails_saying_something_else_closed_the_session_of_the_endpoints_process_lock_before_its_release() =>
      (_disposalException?.ToString()).Must().Contain($"The database session that held the database process lock \"Compze.Tessaging.Endpoint:{DatabaseOwningEndpoint.Name}\" was closed before its hold released the lock");

   [PCT] public void the_disposal_fails_saying_to_register_the_test_databases_on_a_root_that_outlives_the_endpoint_with_the_endpoint_in_a_clone_of_it() =>
      (_disposalException?.ToString()).Must().Contain("Register the test databases on a root container that outlives the endpoint, and build the endpoint in a clone of that root");
}
