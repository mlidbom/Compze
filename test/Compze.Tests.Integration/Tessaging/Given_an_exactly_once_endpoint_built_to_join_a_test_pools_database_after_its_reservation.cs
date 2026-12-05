using Compze.Contracts.Exceptions;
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

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.Tessaging;

///<summary>An exactly-once endpoint, Beta, built in a second host to join a domain database of a server's test database pool, which Alpha,<br/>
/// the first host's endpoint, reserved as it started. The pool set the database up with Alpha's tables as it reserved it, and lacks<br/>
/// Beta's, numbered 2. SQLite's pools leave every schema to its users, so this is for the servers.</summary>
public class Given_an_exactly_once_endpoint_built_to_join_a_test_pools_database_after_its_reservation : UniversalTestBase
{
   const string DomainDatabaseName = "DatabaseReservedBeforeItsSecondEndpoint";

   readonly IDependencyInjectionContainer _rootContainer;
   readonly TestingEndpointHost _firstHost;
   readonly TestingEndpointHost _secondHost;

   public Given_an_exactly_once_endpoint_built_to_join_a_test_pools_database_after_its_reservation()
   {
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer())
                              .Build();
      _firstHost = CurrentTestsEndpointHost.Create(_rootContainer);
      _secondHost = CurrentTestsEndpointHost.Create(_rootContainer);
      _firstHost.RegisterEndpoint(new AlphaDeclaration(), new EnvironmentJoiningANamedDomainDatabase(_firstHost.Environment, DomainDatabaseName));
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
      Assert.SkipWhen(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory, "SQLite's pools leave every schema to its users.");

      var thrown = Invoking(() => _secondHost.RegisterEndpoint(new BetaDeclaration(), new EnvironmentJoiningANamedDomainDatabase(_secondHost.Environment, DomainDatabaseName)))
                  .Must().Throw<Exception>().Which;

      TheStateAssertionIn(thrown).Message.Must().Contain("TestDatabaseSchemas.CreatedByTheirUsers");
   }

   ///<summary>The assertion that failed, which a DI container may wrap in an exception of its own.</summary>
   static StateAssertionFailedException TheStateAssertionIn(Exception thrown)
   {
      for(var exception = thrown; exception is not null; exception = exception.InnerException)
         if(exception is StateAssertionFailedException assertion) return assertion;
      throw new InvalidOperationException($"No {nameof(StateAssertionFailedException)} in what the build threw: {thrown}");
   }

   class AlphaDeclaration : ExactlyOnceEndpointDeclaration<AlphaDeclaration>, IEndpointIdentity
   {
      public static string Name => "Alpha";
      public static EndpointId Id { get; } = new(Guid.Parse("3B8E6C51-2F4A-4D97-B0E3-5C1A9D7F2E68"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   class BetaDeclaration : ExactlyOnceEndpointDeclaration<BetaDeclaration>, IEndpointIdentity
   {
      public static string Name => "Beta";
      public static EndpointId Id { get; } = new(Guid.Parse("D46F1A2B-8C93-4E05-A7B6-0F2E9C4D8A13"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }
}
