using System.Data.Common;
using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.DbPoolLendingTimes;

///<summary>The SQL engine whose databases are measured being lent: how a pool of its databases is registered, and how a database of it is<br/>
/// written to.</summary>
sealed class MeasuredEngine
{
   readonly Func<IComponentRegistrar, IComponentRegistrar> _registerTheProvider;
   readonly DbProviderFactory _driver;

   MeasuredEngine(Func<IComponentRegistrar, IComponentRegistrar> registerTheProvider, DbProviderFactory driver)
   {
      _registerTheProvider = registerTheProvider;
      _driver = driver;
   }

   ///<summary>The engine named <paramref name="name"/> as in the test combinations, as <c>PgSql</c>, or null for a name of none.</summary>
   internal static MeasuredEngine? Named(string name) => name switch
   {
      "PgSql" => new MeasuredEngine(registrar => registrar.PgSqlDbPoolSqlLayer(), NpgsqlFactory.Instance),
      "MySql" => new MeasuredEngine(registrar => registrar.MySqlDbPoolSqlLayer(), MySqlConnectorFactory.Instance),
      "MsSql" => new MeasuredEngine(registrar => registrar.MsSqlDbPoolSqlLayer(), SqlClientFactory.Instance),
      _       => null
   };

   ///<summary>A container of its own, holding a <see cref="Compze.DbPool.DbPool"/> of this engine whose reservations last ten minutes: the pool is<br/>
   /// returned when the container is disposed.</summary>
   internal IDependencyInjectionContainer NewPoolContainer()
   {
      var builder = new MicrosoftContainerBuilder();
      _registerTheProvider(builder.Registrar.DbPool(TimeSpan.FromMinutes(10)));
      return builder.Build();
   }

   ///<summary>Creates a table in the database <paramref name="connectionString"/> connects to, so that it needs a reset before it is lent again.</summary>
   internal void WriteTo(string connectionString)
   {
      using var connection = _driver.CreateConnection()!;
      connection.ConnectionString = connectionString;
      connection.Open();
      using var command = connection.CreateCommand();
      command.CommandText = "CREATE TABLE written_by_the_measurement (id int)";
      command.ExecuteNonQuery();
   }
}
