using Compze.Hosting.Configuration;
using Compze.Contracts.Exceptions;
using Compze.Sql.Sqlite.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Must;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.xUnitBDD;

namespace Compze.Tests.Integration.Sql.DocumentDb;

public class When_named_domain_databases_use_a_SQLite_memory_test_pool
{
   static IDependencyInjectionContainer CreateRoot()
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.SqliteMemoryTestDatabases(TimeSpan.FromMinutes(30))
             .RequireCommonTestTypeMappings()
             .SystemTextJsonDocumentDbSerializer();
      return builder.Build();
   }

   static IDependencyInjectionContainer OpenDatabase(IDependencyInjectionContainer root, string reservationName)
   {
      var builder = root.CreateCloneContainerBuilder();
      builder.Registrar.SqliteDomainDatabase(reservationName).SqliteDocumentDbSqlLayer().DocumentDb();
      return builder.Build();
   }

   [XF] public void sibling_clones_read_the_same_document_only_when_they_declare_the_same_database()
   {
      // The document db's SQL layer also uses the separately named type-id interner database.
      var user = new User { Email = "pooled@example.test" };
      using var root = CreateRoot();
      using(var writer = OpenDatabase(root, "first"))
         writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(user));

      using var reader = OpenDatabase(root, "first");
      reader.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<User>(user.Id)).Email.Must().Be(user.Email);
      using var other = OpenDatabase(root, "second");
      other.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().TryGet<User>(user.Id, out _)).Must().BeFalse();
   }

   [XF] public void selecting_a_test_pool_after_a_named_database_declaration_fails_during_registration()
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.JSonAppConfigFileConfigurationParameterProvider();
      builder.Registrar.SqliteDomainDatabase("Hub");

      Action selectPool = () => builder.Registrar.SqliteMemoryTestDatabases();
      selectPool.Must().Throw<StateAssertionFailedException>().Which.Message.Must().Contain("before declaring any named domain database");
   }

   [XF] public void declaring_a_PostgreSQL_database_on_the_SQLite_pool_rejects_the_provider_mismatch()
   {
      using var root = CreateRoot();
      var builder = root.CreateCloneContainerBuilder();
      builder.Registrar.PgSqlDomainDatabase("first").PgSqlDocumentDbSqlLayer().DocumentDb();
      Action read = () =>
      {
         using var database = builder.Build();
         database.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<User>(Guid.NewGuid()));
      };
      read.Must().Throw<Exception>().Which.ToString().Must().Contain("This test pool supplies");
   }
}
