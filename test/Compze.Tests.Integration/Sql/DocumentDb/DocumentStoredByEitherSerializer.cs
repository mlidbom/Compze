using Compze.Sql.Sqlite.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Serialization.Newtonsoft.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

namespace Compze.Tests.Integration.Sql.DocumentDb;

static class DocumentStoredByEitherSerializer
{
   internal static void Store<T>(T document) where T : class
   {
      using var root = Root();
      using var writer = Documents(root, PCTSerializerAttribute.Serializer);
      writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(Guid.NewGuid(), document));
   }

   internal static void StoreAndRead<T>(T document, Action<T> check) where T : class
   {
      using var root = Root();
      var serializer = PCTSerializerAttribute.Serializer;
      var key = Guid.NewGuid();
      using(var writer = Documents(root, serializer))
      {
         writer.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, document));
         check(writer.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<T>(key)));
      }

      using var reader = Documents(root, serializer == Serializer.Newtonsoft ? Serializer.SystemTextJson : Serializer.Newtonsoft);
      check(reader.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<T>(key)));
   }

   internal static IDependencyInjectionContainer Root()
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.SqliteMemoryTestDatabases().RequireIntegrationTestTypeMappings();
      return builder.Build();
   }

   internal static IDependencyInjectionContainer Documents(IDependencyInjectionContainer root, Serializer serializer)
   {
      var builder = root.CreateCloneContainerBuilder();
      var registrar = builder.Registrar.SqliteDomainDatabase("documents").SqliteDocumentDbSqlLayer().DocumentDb();
      if(serializer == Serializer.Newtonsoft) registrar.NewtonsoftDocumentDbSerializer();
      else registrar.SystemTextJsonDocumentDbSerializer();
      return builder.Build();
   }
}
