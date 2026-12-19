using Compze.Must;
using Compze.TypeIdentifiers.Interning.Specifications.TestInfrastructure;
using Microsoft.Extensions.Time.Testing;
using Names = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Names;
using Strings = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Strings;

namespace Compze.TypeIdentifiers.Interning.Specifications;

public class When_a_type_is_first_seen
{
   [EachDatabaseTheory] public void its_spelling_and_fname_are_dated_by_the_containers_clock()
   {
      var clock = new FakeTimeProvider();
      var map = new TypeMapBuilder().MapTypesFromAssemblyContaining<UserRegistered>().Build();
      using var theInterner = new InternerOnAPooledDatabase("first-seen", map, clock);
      clock.Advance(TimeSpan.FromDays(7));
      var id = theInterner.Interner.GetOrInternId(map.GetId(typeof(UserRegistered)));

      using var connection = theInterner.Database.OpenConnection();
      using var command = connection.CreateCommand();
      command.CommandText = $"""
                             SELECT s.{Strings.FirstSeenUtc}, n.{Names.FirstSeenUtc}
                             FROM {Strings.TableName} s JOIN {Names.TableName} n ON s.{Strings.TypeId} = n.{Names.TypeId}
                             WHERE s.{Strings.TypeId} = @id
                             """;
      var parameter = command.CreateParameter();
      parameter.ParameterName = "id";
      parameter.Value = id;
      command.Parameters.Add(parameter);
      using var reader = command.ExecuteReader();
      reader.Read().Must().BeTrue();
      reader.GetDateTime(0).Must().Be(clock.GetUtcNow().UtcDateTime);
      reader.GetDateTime(1).Must().Be(clock.GetUtcNow().UtcDateTime);
   }
}
