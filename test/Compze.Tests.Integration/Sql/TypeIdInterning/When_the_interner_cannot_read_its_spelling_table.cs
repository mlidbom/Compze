using System.Data.Common;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb;
using Compze.DocumentDb.Exceptions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

public class When_the_interner_cannot_read_its_spelling_table
{
   [PCT] public void a_known_type_is_answered_from_memory_and_an_unknown_type_requires_the_database()
   {
      const string database = "lookup-without-spellings";
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //The specification renames a table of the database, so the database's schema is its own, not one the pool keeps.
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers)
             .CurrentTestsStandaloneStorage(database).RequireIntegrationTestTypeMappings().DocumentDb();
      using IDependencyInjectionContainer container = builder.Build();
      var map = container.Resolve<ITypeMap>();
      var interner = container.Resolve<ITypeIdInterner>();
      var known = map.GetId(typeof(CQRS.UserRegistered));
      var stored = interner.GetOrInternId(known);

      var occupied = Guid.NewGuid();
      container.ExecuteUnitOfWork(scope => scope.Resolve<IDocumentDbUpdater>().Save(occupied, "stored by another type"));

      RenameTheSpellingTable(container.Resolve<global::Compze.DbPool.IDbPool>().ConnectionStringFor(database));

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
      Invoking(() => interner.InternedIdsOf(map.GetId(typeof(DateOnly)))).Must().Throw<DbException>()
              .Which.Message.Must().Satisfy(it => it.Contains(TypeIdsTableSchema.Strings.TableName, StringComparison.OrdinalIgnoreCase));
   }

   static void RenameTheSpellingTable(string connectionString)
   {
      var (provider, rename) = TestEnv.SqlLayer.ValueFor<(DbProviderFactory, string)>(
         msSql: (SqlClientFactory.Instance, $"EXEC sp_rename '{TypeIdsTableSchema.Strings.TableName}', 'UnavailableSpellings'"),
         mySql: (MySqlConnectorFactory.Instance, $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings"),
         pgSql: (NpgsqlFactory.Instance, $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings"));
      using var connection = provider.CreateConnection()!;
      connection.ConnectionString = connectionString;
      connection.Open();
      using var command = connection.CreateCommand();
      command.CommandText = rename;
      command.ExecuteNonQuery();
   }
}
