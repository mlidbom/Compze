using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;
using Compze.Sql.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.SharedDomainDatabases;

///<summary>An exactly-once endpoint, Beta, built in a second host to join a domain database of a server's test database pool, which Alpha,<br/>
/// the first host's endpoint, reserved as it started. The pool set the database up with Alpha's tables as it reserved it, and lacks<br/>
/// Beta's, numbered 2.</summary>
public class Given_an_exactly_once_endpoint_built_to_join_a_test_pools_database_after_its_reservation : UniversalTestBase
{
   const string DomainDatabaseName = "DatabaseReservedBeforeItsSecondEndpoint";

   readonly IDependencyInjectionContainer _rootContainer;
   readonly TestingEndpointHost _firstHost;
   readonly TestingEndpointHost _secondHost;

   public Given_an_exactly_once_endpoint_built_to_join_a_test_pools_database_after_its_reservation()
   {
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded())
                              .Build();
      _firstHost = MatrixEndpointHost.Create(_rootContainer);
      _secondHost = MatrixEndpointHost.Create(_rootContainer);
      _firstHost.RegisterEndpoint(new AlphaDeclaration(), new NamedDomainDatabaseEnvironment(_firstHost.Environment, DomainDatabaseName));
   }

   protected override async Task InitializeAsyncInternal() => await _firstHost.StartAsync();

   protected override async Task DisposeAsyncInternal()
   {
      await _secondHost.DisposeAsync();
      await _firstHost.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public void its_build_throws_naming_the_pools_that_leave_the_schemas_to_their_users()
   {
      var thrown = Invoking(() => _secondHost.RegisterEndpoint(new BetaDeclaration(), new NamedDomainDatabaseEnvironment(_secondHost.Environment, DomainDatabaseName)))
                  .Must().Throw<Exception>().Which;

      var poolFailure = thrown.GetBaseException();
      poolFailure.Message.Must().Contain("TestDatabaseSchemas.CreatedByUsers");
   }

   class AlphaDeclaration : ExactlyOnceEndpointDeclaration<AlphaDeclaration>, IEndpointIdentity
   {
      public static string Name => "Alpha";
      public static EndpointId Id { get; } = new(Guid.Parse("3B8E6C51-2F4A-4D97-B0E3-5C1A9D7F2E68"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   class BetaDeclaration : ExactlyOnceEndpointDeclaration<BetaDeclaration>, IEndpointIdentity
   {
      public static string Name => "Beta";
      public static EndpointId Id { get; } = new(Guid.Parse("D46F1A2B-8C93-4E05-A7B6-0F2E9C4D8A13"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }
}
