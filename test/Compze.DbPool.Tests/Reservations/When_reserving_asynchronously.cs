using System.Data;
using Compze.Must;
using Compze.DbPool.Tests.Infrastructure.XUnit;
using Xunit;

namespace Compze.DbPool.Tests.Reservations;

public class When_reserving_asynchronously : DbPoolTestBase
{
   const string ReservedSynchronouslyFirst = "reserved synchronously first";
   readonly string _reservedSynchronously;

   public When_reserving_asynchronously() => _reservedSynchronously = Pool.ConnectionStringFor(ReservedSynchronouslyFirst);

   [PCT] public async Task a_name_reserved_synchronously_before_is_given_the_same_connection_string() =>
      (await Pool.ConnectionStringForAsync(ReservedSynchronouslyFirst)).Must().Be(_reservedSynchronously);

   [PCT] public async Task different_names_are_given_different_connection_strings() =>
      (await Pool.ConnectionStringForAsync("first")).Must().NotBe(await Pool.ConnectionStringForAsync("second"));

   [PCT] public async Task a_connection_to_the_database_opens()
   {
      await using var connection = CreateConnection(await Pool.ConnectionStringForAsync("reserved asynchronously"));
      await connection.OpenAsync(TestContext.Current.CancellationToken);
      connection.State.Must().Be(ConnectionState.Open);
   }
}
