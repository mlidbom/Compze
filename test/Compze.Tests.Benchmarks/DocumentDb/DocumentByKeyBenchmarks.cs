using BenchmarkDotNet.Attributes;
using Compze.DbPool.PostgreSql;
using Compze.DbPool.Sqlite;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.DocumentDb;
using Compze.DocumentDb.PostgreSql.Wiring;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Sql.PostgreSql.Wiring;
using Compze.Sql.Sqlite.Wiring;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.TypeIdentifiers.Interning;

namespace Compze.Tests.Benchmarks.DocumentDb;

/// <summary>A warm document db reading one existing key in a fresh scope with 200 distinct, GUID-mapped
/// types already interned. Each lookup reaches the document table.</summary>
[MemoryDiagnoser]
public class DocumentByKeyBenchmarks
{
   public enum Database { Sqlite, PostgreSql }

   [Params(Database.Sqlite, Database.PostgreSql)] public Database Provider { get; set; }
   readonly Guid _key = Guid.NewGuid();
   IDependencyInjectionContainer _container = null!;

   [GlobalSetup] public void StoreTheDocumentAndInternTheTypes()
   {
      var builder = new MicrosoftContainerBuilder();
      var duration = TimeSpan.FromMinutes(15);
      var registrar = Provider == Database.Sqlite
                         ? builder.Registrar.SqliteTestDatabases(duration).SqliteDomainDatabase("DocumentByKey").SqliteDocumentDbSqlLayer()
                         : builder.Registrar.PgSqlTestDatabases(duration).PgSqlDomainDatabase("DocumentByKey").PgSqlDocumentDbSqlLayer();
      registrar.RequireMappedTypesFromAssemblyContaining<DocumentByKeyBenchmarks>().SystemTextJsonDocumentDbSerializer().DocumentDb();
      _container = builder.Build();
      var typeMap = _container.Resolve<ITypeMap>();
      var interner = _container.Resolve<ITypeIdInterner>();
      foreach(var type in DocumentTypes) interner.GetOrInternId(typeMap.GetId(type));
      _container.ExecuteUnitOfWork(scope => scope.Resolve<IDocumentDbUpdater>().Save(_key, new StoredValue<int> { Value = 42 }));
      if(GetByKey() != 42) throw new InvalidOperationException("The stored document did not round-trip.");
   }

   [Benchmark] public int GetByKey() =>
      _container.ExecuteInIsolatedScope(scope => scope.Resolve<IDocumentDbReader>().Get<StoredValue<int>>(_key).Value);

   [GlobalCleanup] public void DisposeContainer() => _container.Dispose();

   sealed class StoredValue<T>
   {
      public T? Value { get; set; }
   }

   static readonly Type[] DocumentTypes = [..typeof(object).Assembly.GetExportedTypes()
      .Where(it => !it.ContainsGenericParameters && !it.IsByRefLike && !it.IsPointer && it != typeof(void))
      .OrderBy(it => it.FullName, StringComparer.Ordinal).Prepend(typeof(int)).Distinct().Take(200)
      .Select(it => typeof(StoredValue<>).MakeGenericType(it))];

   internal static void DeclareDocumentTypes(IAssemblyTypeMappingRegistrar registrar)
   {
      var map = typeof(IAssemblyTypeMappingRegistrar).GetMethod(nameof(IAssemblyTypeMappingRegistrar.Map))!;
      for(var index = 0; index < DocumentTypes.Length; index++)
         map.MakeGenericMethod(DocumentTypes[index]).Invoke(registrar, [$"6e192c9c-9a7a-4da9-be3e-{index:X12}"]);
   }
}
