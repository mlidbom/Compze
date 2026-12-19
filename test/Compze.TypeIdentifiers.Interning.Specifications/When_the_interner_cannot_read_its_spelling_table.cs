using System.Data.Common;
using Compze.Must;
using Compze.TypeIdentifiers.Interning.Specifications.TestInfrastructure;
using static Compze.Must.MustActions;

namespace Compze.TypeIdentifiers.Interning.Specifications;

public class When_the_interner_cannot_read_its_spelling_table
{
   [EachDatabaseTheory] public void a_known_type_is_answered_from_memory_and_an_unknown_type_requires_the_database()
   {
      var map = new TypeMapBuilder().MapTypesFromAssemblyContaining<UserRegistered>().Build();
      using var theInterner = new InternerOnAPooledDatabase("lookup-without-spellings", map);
      var interner = theInterner.Interner;
      var known = map.GetId(typeof(UserRegistered));
      var stored = interner.GetOrInternId(known);

      MoveTheSpellingTableAwayFromItsName(theInterner.Database);

      var cold = TypeIdInterner.For(theInterner.Persistence, map);
      cold.LoadedInternedIdsOf(known).Count.Must().Be(0);
      interner.LoadedInternedIdsOf(map.GetId(typeof(Version))).Count.Must().Be(0);
      interner.LoadedInternedIdsOf(known).Single().Must().Be(stored);
      interner.InternedIdsOf(known).Single().Must().Be(stored);
      interner.GetOrInternId(known).Must().Be(stored);
      interner.GetTypeId(stored).Must().Be(known);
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
      command.CommandText = EachDatabaseTheoryAttribute.Database switch
      {
         Database.MsSql => $"IF SCHEMA_ID('Unavailable') IS NULL EXEC('CREATE SCHEMA Unavailable'); ALTER SCHEMA Unavailable TRANSFER dbo.{TypeIdsTableSchema.Strings.TableName}",
         Database.MySql or Database.PgSql => $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings",
         _ => throw new InvalidOperationException($"{EachDatabaseTheoryAttribute.Database} is no database the interner keeps its tables in.")
      };
      command.ExecuteNonQuery();
   }
}
