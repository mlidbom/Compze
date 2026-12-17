using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Microsoft.Extensions.Time.Testing;
using Names = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Names;
using Strings = Compze.TypeIdentifiers.Interning.TypeIdsTableSchema.Strings;

namespace Compze.Tests.Integration.Sql.TypeIdInterning;

public class When_a_type_is_first_seen
{
   [PCT] public void its_spelling_and_fname_are_dated_by_the_containers_clock()
   {
      const string database = "first-seen";
      var clock = new FakeTimeProvider();
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock))
             .CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers)
             .CurrentTestsStandaloneStorage(database).RequireIntegrationTestTypeMappings().DocumentDb();
      using IDependencyInjectionContainer container = builder.Build();
      var interner = container.Resolve<ITypeIdInterner>();
      clock.Advance(TimeSpan.FromDays(7));
      var id = interner.GetOrInternId(container.Resolve<ITypeMap>().GetId(typeof(CQRS.UserRegistered)));

      using var connection = container.Resolve<global::Compze.DbPool.IDbPool>().DatabaseFor(database).OpenConnection();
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
