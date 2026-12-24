using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Tests.Common.Matrix;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.Matrix;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Sql.DocumentDb;

///<summary>Stores documents in a document db on a database of the current test's sql layer, and reads them back: in the container that<br/>
/// stored them, and in a container of their own, which can only read them from the database.</summary>
static class DocumentRoundTrip
{
   internal static void Store<T>(T document) where T : class
   {
      using var root = CreateRootContainer();
      using var writer = CreateDocumentDbContainer(root);
      writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(Guid.NewGuid(), document));
   }

   internal static void StoreAndRead<T>(T document, Action<T> check) where T : class
   {
      using var root = CreateRootContainer();
      var key = Guid.NewGuid();
      using(var writer = CreateDocumentDbContainer(root))
      {
         writer.ScopeFactory.ExecuteUnitOfWork(scope => scope.DocumentDbUpdater().Save(key, document));
         check(writer.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<T>(key)));
      }

      using var reader = CreateDocumentDbContainer(root);
      check(reader.ScopeFactory.ExecuteInIsolatedScope(scope => scope.DocumentDbReader().Get<T>(key)));
   }

   internal static IDependencyInjectionContainer CreateRootContainer()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.RegisterMatrixDbPoolIfNeeded().RequireIntegrationTestTypeMappings();
      return builder.Build();
   }

   internal static IDependencyInjectionContainer CreateDocumentDbContainer(IDependencyInjectionContainer root)
   {
      var builder = root.CreateCloneContainerBuilder();
      builder.Registrar.RegisterMatrixStandaloneStorage("documents").DocumentDb();
      return builder.Build();
   }
}
