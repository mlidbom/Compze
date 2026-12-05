using Compze.Sql.Sqlite.Testing;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.DocumentDb;
using Compze.DocumentDb.Exceptions;
using Compze.DocumentDb.Sqlite.Wiring;
using Compze.DocumentDb.Wiring;
using Compze.Serialization.SystemTextJson.Wiring;
using Compze.Must;
using Compze.Sql.Sqlite.Wiring;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Compze.xUnitBDD;
using Microsoft.Data.Sqlite;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

public class When_the_interner_cannot_read_its_spelling_table
{
   [XF] public void a_known_type_is_answered_from_memory_and_an_unknown_type_requires_the_database()
   {
      const string database = "lookup-without-spellings";
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.SqliteMemoryTestDatabases().SqliteDomainDatabase(database).SqliteDocumentDbSqlLayer().RequireIntegrationTestTypeMappings().SystemTextJsonDocumentDbSerializer().DocumentDb();
      using IDependencyInjectionContainer container = builder.Build();
      var map = container.Resolve<ITypeMap>();
      var interner = container.Resolve<ITypeIdInterner>();
      var known = map.GetId(typeof(CQRS.UserRegistered));
      var stored = interner.GetOrInternId(known);

      var occupied = Guid.NewGuid();
      container.ExecuteUnitOfWork(scope => scope.Resolve<IDocumentDbUpdater>().Save(occupied, "stored by another type"));

      using var connection = new SqliteConnection(container.Resolve<global::Compze.DbPool.IDbPool>().ConnectionStringFor($"{database}.TypeIdInterner"));
      connection.Open();
      using var command = connection.CreateCommand();
      command.CommandText = $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings";
      command.ExecuteNonQuery();

      var cold = TypeIdInterner.For(container.Resolve<ITypeIdInternerPersistence>(), map);
      cold.LoadedInternedIdsOf(known).Count.Must().Be(0);
      interner.LoadedInternedIdsOf(map.GetId(typeof(Version))).Count.Must().Be(0);
      interner.LoadedInternedIdsOf(known).Single().Must().Be(stored);
      interner.InternedIdsOf(known).Single().Must().Be(stored);
      interner.GetOrInternId(known).Must().Be(stored);
      interner.GetTypeId(stored).Must().Be(known);
      container.ExecuteInIsolatedScope(scope =>
      {
         var documents = scope.Resolve<IDocumentDb>();
         foreach(var key in new[] { Guid.NewGuid(), occupied })
         {
            documents.TryGet<Version>(key, typeof(Version), out _, [], useUpdateLock: false).Must().BeFalse();
            Invoking(() => documents.Remove(key, typeof(Version))).Must().Throw<NoSuchDocumentException>();
            documents.Update([new(key.ToString(), new Version(1, 0))], []);
         }
      });
      Invoking(() => interner.InternedIdsOf(map.GetId(typeof(DateOnly)))).Must().Throw<SqliteException>()
              .Which.Message.Must().Contain(TypeIdsTableSchema.Strings.TableName);
   }
}
