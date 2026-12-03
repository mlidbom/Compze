using Compze.DbPool.Sqlite;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Must;
using Compze.Sql.Sqlite.Wiring;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Compze.TypeIdentifiers.Interning.Sqlite.Wiring;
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
      builder.Registrar.SqliteMemoryTestDatabases().SqliteDomainDatabase(database).SqliteTypeIdInterner().RequireIntegrationTestTypeMappings();
      using IDependencyInjectionContainer container = builder.Build();
      var map = container.Resolve<ITypeMap>();
      var interner = container.Resolve<ITypeIdInterner>();
      var known = map.GetId(typeof(CQRS.UserRegistered));
      var stored = interner.GetOrInternId(known);

      using var connection = new SqliteConnection(container.Resolve<global::Compze.DbPool.DbPool>().ConnectionStringFor($"{database}.TypeIdInterner"));
      connection.Open();
      using var command = connection.CreateCommand();
      command.CommandText = $"ALTER TABLE {TypeIdsTableSchema.Strings.TableName} RENAME TO UnavailableSpellings";
      command.ExecuteNonQuery();

      interner.InternedIdsOf(known).Single().Must().Be(stored);
      interner.GetOrInternId(known).Must().Be(stored);
      interner.GetTypeId(stored).Must().Be(known);
      Invoking(() => interner.InternedIdsOf(map.GetId(typeof(DateOnly)))).Must().Throw<SqliteException>()
              .Which.Message.Must().Contain(TypeIdsTableSchema.Strings.TableName);
   }
}
