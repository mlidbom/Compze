using System.Data.Common;
using Compze.DbPool;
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
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Xunit;
using Compze.Sql.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.SharedDomainDatabases;

///<summary>Two exactly-once endpoints, Alpha and then Beta, built to join one domain database that a server's test database pool<br/>
/// reserves. What their tables are named depends on the pool's <see cref="TestDatabaseSchemas"/>.</summary>
public abstract class Given_two_exactly_once_endpoints_joining_one_database_of_a_test_pool : UniversalTestBase
{
   const string DomainDatabaseName = "DatabaseOfTwoEndpoints";

   readonly IDependencyInjectionContainer _rootContainer;
   readonly TestingEndpointHost _host;

   Given_two_exactly_once_endpoints_joining_one_database_of_a_test_pool(TestDatabaseSchemas schemas)
   {
      _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                              ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded(schemas))
                              .Build();
      _host = MatrixEndpointHost.Create(_rootContainer);
      _host.RegisterEndpoint(new AlphaDeclaration(), new NamedDomainDatabaseEnvironment(_host.Environment, DomainDatabaseName));
      _host.RegisterEndpoint(new BetaDeclaration(), new NamedDomainDatabaseEnvironment(_host.Environment, DomainDatabaseName));
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   ///<summary>The names of the inbox tables in the database, in lower case, as PostgreSQL stores unquoted identifiers.</summary>
   protected IReadOnlyList<string> GetInboxTableNames()
   {
      var schemaPredicate = TestEnv.SqlLayer.ValueFor(msSql: "TABLE_SCHEMA = SCHEMA_NAME()", pgSql: "table_schema = current_schema()", mySql: "TABLE_SCHEMA = DATABASE()");
      using var connection = _rootContainer.RootResolver.Resolve<DbPool.IDbPool>().GetDatabase(DomainDatabaseName).OpenConnection();
      using var command = connection.CreateCommand();
      command.CommandText = $"SELECT LOWER(TABLE_NAME) FROM INFORMATION_SCHEMA.TABLES WHERE {schemaPredicate} AND LOWER(TABLE_NAME) LIKE '%inboxtessages'";
      using var reader = command.ExecuteReader();
      var names = new List<string>();
      while(reader.Read()) names.Add(reader.GetString(0));
      return names;
   }

   public class whose_pool_sets_the_schemas_up() : Given_two_exactly_once_endpoints_joining_one_database_of_a_test_pool(TestDatabaseSchemas.CreatedByPool)
   {
      [PCT] public void the_tables_of_the_endpoint_built_first_are_numbered_1_and_those_of_the_one_built_second_2() =>
         GetInboxTableNames().Order().Must().SequenceEqual(["e1_inboxtessages", "e2_inboxtessages"]);
   }

   public class whose_pool_leaves_the_schemas_to_their_users() : Given_two_exactly_once_endpoints_joining_one_database_of_a_test_pool(TestDatabaseSchemas.CreatedByUsers)
   {
      [PCT] public void each_endpoints_tables_are_named_after_it_as_in_production() =>
         GetInboxTableNames().Order().Must().SequenceEqual(["alpha_inboxtessages", "beta_inboxtessages"]);
   }

   class AlphaDeclaration : ExactlyOnceEndpointDeclaration<AlphaDeclaration>, IEndpointIdentity
   {
      public static string Name => "Alpha";
      public static EndpointId Id { get; } = new(Guid.Parse("9A9A3002-3856-44C9-8971-175E8EA18A46"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   class BetaDeclaration : ExactlyOnceEndpointDeclaration<BetaDeclaration>, IEndpointIdentity
   {
      public static string Name => "Beta";
      public static EndpointId Id { get; } = new(Guid.Parse("F3C51E0A-7B29-4D86-9E14-2A6B08D7C953"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }
}
