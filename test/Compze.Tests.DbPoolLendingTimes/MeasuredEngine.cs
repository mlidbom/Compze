using System.Data.Common;
using Compze.DbPool;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;

namespace Compze.Tests.DbPoolLendingTimes;

///<summary>The SQL engine whose databases are measured being lent: how a pool of its databases is registered, and how a database of it is<br/>
/// written to.</summary>
sealed class MeasuredEngine
{
   readonly Func<TimeSpan, IDbPool> _newPool;
   readonly DbProviderFactory _driver;

   MeasuredEngine(Func<TimeSpan, IDbPool> newPool, DbProviderFactory driver)
   {
      _newPool = newPool;
      _driver = driver;
   }

   ///<summary>The engine named <paramref name="name"/> as in the test combinations, as <c>PgSql</c>, or null for a name of none.</summary>
   internal static MeasuredEngine? Named(string name) => name switch
   {
      "PgSql" => new MeasuredEngine(reservationLength => IDbPool.PgSql(reservationLength), NpgsqlFactory.Instance),
      "MySql" => new MeasuredEngine(reservationLength => IDbPool.MySql(reservationLength), MySqlConnectorFactory.Instance),
      "MsSql" => new MeasuredEngine(reservationLength => IDbPool.MsSql(reservationLength), SqlClientFactory.Instance),
      _       => null
   };

   ///<summary>An <see cref="IDbPool"/> of this engine whose reservations last ten minutes: it returns its databases when it is disposed.</summary>
   internal IDbPool NewPool() => _newPool(TimeSpan.FromMinutes(10));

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
