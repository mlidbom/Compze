using Compze.Contracts.Exceptions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.MicrosoftSql.Wiring;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Hosting.Testing.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.MicrosoftSql.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_named_domain_databases_use_a_test_pool
{
   static IDependencyInjectionContainer CreateRoot()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TimeSpan.FromMinutes(30))
             .RequireCommonTestTypeMappings();
      return builder.Build();
   }

   static IDependencyInjectionContainer OpenDatabase(IDependencyInjectionContainer root, string reservationName)
   {
      var builder = root.CreateCloneContainerBuilder();
      builder.Registrar.CurrentTestsStandaloneStorage(reservationName).DocumentDb();
      return builder.Build();
   }

   ///<summary>A connection string of the current test's sql layer, well formed, that names a server no name resolves to: a connection<br/>
   /// through it fails.</summary>
   static string AConnectionStringThatReachesNoServer() =>
      TestEnv.SqlLayer.ValueFor(msSql: "Server=no-server.invalid;Database=nowhere;User ID=nobody;Password=none;TrustServerCertificate=True",
                                mySql: "Server=no-server.invalid;Database=nowhere;User ID=nobody;Password=none",
                                pgSql: "Host=no-server.invalid;Database=nowhere;Username=nobody;Password=none");

   static IDependencyInjectionContainer OpenDatabaseDeclaredWithAConnectionStringThatReachesNoServer(IDependencyInjectionContainer root, string databaseName)
   {
      var builder = root.CreateCloneContainerBuilder();
      builder.Registrar.CurrentTestsStandaloneStorage(databaseName, AConnectionStringThatReachesNoServer()).DocumentDb();
      return builder.Build();
   }

   [PCT] public void a_database_declared_with_a_connection_string_that_reaches_no_server_stores_in_the_pools_database_for_its_name()
   {
      var user = new User { Email = "pooled@example.test" };
      using var root = CreateRoot();
      using(var writer = OpenDatabaseDeclaredWithAConnectionStringThatReachesNoServer(root, "first"))
         writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(user));

      using var reader = OpenDatabase(root, "first");
      reader.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<User>(user.Id)).Email.Must().Be(user.Email);
   }

   [PCT] public void sibling_clones_read_the_same_document_only_when_they_declare_the_same_database()
   {
      var user = new User { Email = "pooled@example.test" };
      using var root = CreateRoot();
      using(var writer = OpenDatabase(root, "first"))
         writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(user));

      using var reader = OpenDatabase(root, "first");
      reader.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<User>(user.Id)).Email.Must().Be(user.Email);
      using var other = OpenDatabase(root, "second");
      other.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet<User>(user.Id, out _)).Must().BeFalse();
   }

   [PCT] public void selecting_a_test_pool_after_a_named_database_declaration_fails_during_registration()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.DummyConfigurationParameterProvider();
      TestEnv.SqlLayer.DeclareDatabase(builder.Registrar, "Hub");

      Action selectPool = () => TestEnv.SqlLayer.RegisterDbPool(builder.Registrar);
      selectPool.Must().Throw<StateAssertionFailedException>().Which.Message.Must().Contain("before declaring any named domain database");
   }

   [PCT] public void selecting_a_test_pool_after_a_database_declaration_with_a_connection_string_fails_during_registration()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      TestEnv.SqlLayer.DeclareDatabase(builder.Registrar, "Hub", AConnectionStringThatReachesNoServer());

      Action selectPool = () => TestEnv.SqlLayer.RegisterDbPool(builder.Registrar);
      selectPool.Must().Throw<StateAssertionFailedException>().Which.Message.Must().Contain("before declaring any named domain database");
   }

   [PCT] public void declaring_a_database_of_another_sql_layer_than_the_pools_rejects_the_provider_mismatch()
   {
      using var root = CreateRoot();
      var builder = root.CreateCloneContainerBuilder();
      if(TestEnv.SqlLayer is SqlLayer.PgSql) builder.Registrar.MsSqlDomainDatabase("first").MsSqlDocumentDbSqlLayer().DocumentDb();
      else builder.Registrar.PgSqlDomainDatabase("first").PgSqlDocumentDbSqlLayer().DocumentDb();
      Action read = () =>
      {
         using var database = builder.Build();
         database.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<User>(Guid.NewGuid()));
      };
      read.Must().Throw<Exception>().Which.ToString().Must().Contain("This test pool supplies");
   }
}
