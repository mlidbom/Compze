using Compze.Sql.Sqlite.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tests.Common;

namespace Compze.Tests.Integration.Sql.DocumentDb;

///<summary>Stores documents in a document db on an in-memory SQLite database, and reads them back: in the container that stored them,<br/>
/// and in a container of their own, which can only read them from the database.</summary>
static class DocumentRoundTrip
{
   internal static void Store<T>(T document) where T : class
   {
      using var root = Root();
      using var writer = Documents(root);
      writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(Guid.NewGuid(), document));
   }

   internal static void StoreAndRead<T>(T document, Action<T> check) where T : class
   {
      using var root = Root();
      var key = Guid.NewGuid();
      using(var writer = Documents(root))
      {
         writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, document));
         check(writer.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<T>(key)));
      }

      using var reader = Documents(root);
      check(reader.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<T>(key)));
   }

   internal static IDependencyInjectionContainer Root()
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.SqliteMemoryTestDatabases().RequireIntegrationTestTypeMappings();
      return builder.Build();
   }

   internal static IDependencyInjectionContainer Documents(IDependencyInjectionContainer root)
   {
      var builder = root.CreateCloneContainerBuilder();
      builder.Registrar.SqliteDomainDatabase("documents").SqliteDocumentDbSqlLayer().DocumentDb().SystemTextJsonDocumentDbSerializer();
      return builder.Build();
   }
}
