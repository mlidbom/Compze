using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DbPool.ServiceClient;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.DbPool.Tests.ServiceAddresses;

///<summary>A root whose named domain databases come from a server's test pool, registered with a reservation length and the address of the<br/>
/// DbPool service to reserve from, here one where no service listens. SQLite's pools need no service.</summary>
public class Test_databases_registered_with_a_reservation_length_and_a_DbPool_service_address : UniversalTestBase
{
   ///<summary>A loopback address that no DbPool service of the specifications listens on.</summary>
   static readonly DbPoolServiceAddress AnAddressWhereNoServiceListens = DbPoolServiceAddress.Parse("127.0.0.3:7539");

   [PCT] public async Task a_reservation_is_told_that_nothing_listens_at_the_address_the_registration_names()
   {
      Assert.SkipWhen(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory, "SQLite's pools need no DbPool service.");
      await using var root = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                    ._mutate(it => RegisterTheTestDatabases(it.Registrar.CurrentTestsSerializersIfNotClonedContainer()))
                                    .Build();

      (await InvokingAsync(() => root.Resolve<DbPool>().ConnectionStringForAsync("reserved where no service runs")).Must().ThrowAsync<DbPoolServiceNotFoundException>())
        .Which.Message.Must().Contain($"nothing listens at {AnAddressWhereNoServiceListens}, which the DbPool's registration names");
   }

   static IComponentRegistrar RegisterTheTestDatabases(IComponentRegistrar registrar) => TestEnv.SqlLayer switch
   {
      SqlLayer.MsSql => registrar.MsSqlTestDatabases(TimeSpan.FromMinutes(2), AnAddressWhereNoServiceListens),
      SqlLayer.PgSql => registrar.PgSqlTestDatabases(TimeSpan.FromMinutes(2), AnAddressWhereNoServiceListens),
      SqlLayer.MySql => registrar.MySqlTestDatabases(TimeSpan.FromMinutes(2), AnAddressWhereNoServiceListens),
      var sqlite => throw new ArgumentOutOfRangeException(nameof(sqlite), sqlite, "SQLite's pools need no DbPool service.")
   };
}
