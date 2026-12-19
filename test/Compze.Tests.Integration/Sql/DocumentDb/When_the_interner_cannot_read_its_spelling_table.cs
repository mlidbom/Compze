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
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Sql.DocumentDb;

///<summary>The document db over a type-id interner that can't read its spelling table: a document of a type the interner can't look up<br/>
/// reads as missing, and can be written. Compze.TypeIdentifiers.Interning.Specifications specify the interner's own answers then.</summary>
public class When_the_interner_cannot_read_its_spelling_table
{
   [PCT] public void a_document_of_a_type_it_cannot_look_up_reads_as_missing_and_can_be_written()
   {
      const string database = "lookup-without-spellings";
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //The specification moves a table of the database away from its name, so the database's schema is its own, not one the pool keeps.
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers)
             .CurrentTestsStandaloneStorage(database).RequireIntegrationTestTypeMappings().DocumentDb();
      using IDependencyInjectionContainer container = builder.Build();
      var map = container.Resolve<ITypeMap>();
      var interner = container.Resolve<ITypeIdInterner>();
      var known = map.GetId(typeof(CQRS.UserRegistered));
      var stored = interner.GetOrInternId(known);

      var occupied = Guid.NewGuid();
      container.ExecuteUnitOfWork(scope => scope.Resolve<IDocumentDbUpdater>().Save(occupied, "stored by another type"));

      MoveTheSpellingTableAwayFromItsName(container.Resolve<DbPool.IDbPool>().DatabaseFor(database));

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

   static void MoveTheSpellingTableAwayFromItsName(DbPool.IReservedDatabase database)
   {
      using var connection = database.OpenConnection();
      using var command = connection.CreateCommand();
      //Into a schema of its own, not renamed with sp_rename: that procedure's first run in an instance reads about a hundred pages of
      //   the instance's resource database, one at a time, which is on C: in CI's LocalDB and took 30 s there in CI run 48805197963.
      //todo:compze: DbPool's SQL Server reset leaves user schemas behind, so a pooled database this specification used before has
      //   Unavailable already: delete the IF SCHEMA_ID guard once the installed DbPool service drops leftover schemas on SQL Server
      //   (dbpool-head is fixing it, 2026-12-19).
      command.CommandText = TestEnv.SqlLayer.ValueFor(msSql: $"IF SCHEMA_ID('Unavailable') IS NULL EXEC('CREATE SCHEMA Unavailable'); ALTER SCHEMA Unavailable TRANSFER dbo.{TypeIdsTableSchema.Strings.TableName}",
                                                      mySql: $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings",
                                                      pgSql: $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings");
      command.ExecuteNonQuery();
   }
}
