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
using Compze.Internals.TypeIdentifiers.Interning;
using Compze.Tests.Common.Matrix;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tests.Integration.Sql.DocumentDb;

///<summary>The document db over a type-id interner that can't read its spelling table: a document of a type the interner can't look up<br/>
/// reads as missing, and can be written. Compze.Internals.TypeIdentifiers.Interning.Specifications, in mlidbom/Compze.TypeIdentifiers, specify<br/>
/// the interner's lookup results in this case.</summary>
public class When_the_interner_cannot_read_its_spelling_table
{
   [PCT] public void a_document_of_a_type_it_cannot_look_up_reads_as_missing_and_can_be_written()
   {
      const string database = "lookup-without-spellings";
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      //The specification moves a table, so it creates its own schema instead of using one maintained by the pool.
      builder.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers)
             .RegisterMatrixStandaloneStorage(database).RequireIntegrationTestTypeMappings().DocumentDb();
      using IDependencyInjectionContainer container = builder.Build();
      var map = container.RootResolver.Resolve<ITypeMap>();
      var interner = container.RootResolver.Resolve<ITypeIdInterner>();
      var known = map.GetId(typeof(CQRS.UserRegistered));
      var stored = interner.GetOrInternId(known);

      var occupied = Guid.NewGuid();
      container.ScopeFactory.ExecuteUnitOfWork(scope => scope.Resolve<IDocumentDbUpdater>().Save(occupied, "stored by another type"));

      MakeSpellingTableUnavailable(container.RootResolver.Resolve<DbPool.IDbPool>().GetDatabase(database));

      var cold = TypeIdInterner.For(container.RootResolver.Resolve<ITypeIdInternerPersistence>(), map);
      cold.GetLoadedInternedIds(known).Count.Must().Be(0);
      interner.GetLoadedInternedIds(map.GetId(typeof(Version))).Count.Must().Be(0);
      interner.GetLoadedInternedIds(known).Single().Must().Be(stored);
      interner.GetInternedIds(known).Single().Must().Be(stored);
      interner.GetOrInternId(known).Must().Be(stored);
      interner.GetTypeId(stored).Must().Be(known);
      container.ScopeFactory.ExecuteInIsolatedScope(scope =>
      {
         var documents = scope.Resolve<IDocumentDb>();
         foreach(var key in new[] { Guid.NewGuid(), occupied })
         {
            documents.TryGet<Version>(key, typeof(Version), out _, [], useUpdateLock: false).Must().BeFalse();
            Invoking(() => documents.Remove(key, typeof(Version))).Must().Throw<NoSuchDocumentException>();
            documents.Update([new(key.ToString(), new Version(1, 0))], []);
         }
      });
      Invoking(() => interner.GetInternedIds(map.GetId(typeof(DateOnly)))).Must().Throw<DbException>()
              .Which.Message.Must().Satisfy(it => it.Contains(TypeIdsTableSchema.Strings.TableName, StringComparison.OrdinalIgnoreCase));
   }

   static void MakeSpellingTableUnavailable(DbPool.IReservedDatabase database)
   {
      using var connection = database.OpenConnection();
      using var command = connection.CreateCommand();
      //Into a schema of its own, not renamed with sp_rename: that procedure's first run in an instance reads about a hundred pages of
      //   the instance's resource database, one at a time, which is on C: in CI's LocalDB and took 30 s there in CI run 48805197963.
      command.CommandText = TestEnv.SqlLayer.ValueFor(msSql: $"EXEC('CREATE SCHEMA Unavailable'); ALTER SCHEMA Unavailable TRANSFER dbo.{TypeIdsTableSchema.Strings.TableName}",
                                                      mySql: $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings",
                                                      pgSql: $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings");
      command.ExecuteNonQuery();
   }
}
