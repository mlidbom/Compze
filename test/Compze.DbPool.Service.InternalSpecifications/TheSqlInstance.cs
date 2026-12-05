using System.Data.Common;
using System.Net;
using System.Text.Json;
using Compze.DbPool.MicrosoftSql;
using Compze.DbPool.MySql;
using Compze.DbPool.PostgreSql;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Xunit;

namespace Compze.DbPool.Service.InternalSpecifications;

///<summary>The SQL instance of the engine a specification runs on (<see cref="TestEnv.SqlLayer"/>): the one the tests of this machine use,<br/>
/// as its master connection string in the environment says, or this machine's.</summary>
public sealed class TheSqlInstance
{
   readonly SqlLayer _layer;

   TheSqlInstance(SqlLayer layer) => _layer = layer;

   ///<summary>The instance of the engine the specification runs on. SQLite has none, so a specification on it is skipped.</summary>
   internal static TheSqlInstance OfTheEngineTheSpecificationRunsOn()
   {
      if(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory) Assert.Skip("SQLite has no server for a DbPool service to own.");
      return new TheSqlInstance(TestEnv.SqlLayer);
   }

   internal string MasterConnectionString => _layer switch
   {
      SqlLayer.PgSql => Environment.GetEnvironmentVariable("COMPOSABLE_PGSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING") ?? "Host=localhost;Database=postgres;Username=postgres;Password=Development!1;",
      SqlLayer.MySql => Environment.GetEnvironmentVariable("COMPOSABLE_MYSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING") ?? "Server=localhost;Database=mysql;Uid=root;Pwd=Development!1;",
      SqlLayer.MsSql => Environment.GetEnvironmentVariable("COMPOSABLE_MSSQL_DATABASE_POOL_MASTER_CONNECTIONSTRING") ?? "Data Source=localhost;Initial Catalog=master;Integrated Security=True;TrustServerCertificate=True;",
      _ => throw new ArgumentOutOfRangeException()
   };

   ///<summary>A configuration of a service whose only instance is this one.</summary>
   internal DbPoolServiceConfiguration ConfigurationOwningOnlyThis(string poolName, int registryServerPort, int maximumNumberOfDatabases, TimeSpan howLongAPoolWaits) => new()
   {
      ListenOn = IPAddress.Loopback,
      RegistryServerPort = registryServerPort,
      PoolName = poolName,
      PostgreSql = _layer == SqlLayer.PgSql ? MasterConnectionString : null,
      MySql = _layer == SqlLayer.MySql ? MasterConnectionString : null,
      MicrosoftSql = _layer == SqlLayer.MsSql ? MasterConnectionString : null,
      MaximumNumberOfDatabases = maximumNumberOfDatabases,
      HowLongAPoolWaits = howLongAPoolWaits
   };

   ///<summary>The text of a configuration file of a service whose only instance is this one: listening on the loopback address, at<br/>
   /// <paramref name="registryServerPort"/>, or at a port the operating system picks.</summary>
   internal string ConfigurationFileOwningOnlyThis(int registryServerPort = 0) => JsonSerializer.Serialize(new Dictionary<string, object>
   {
      [nameof(DbPoolServiceConfiguration.ListenOn)] = IPAddress.Loopback.ToString(),
      [nameof(DbPoolServiceConfiguration.RegistryServerPort)] = registryServerPort,
      [_layer switch
      {
         SqlLayer.PgSql => nameof(DbPoolServiceConfiguration.PostgreSql),
         SqlLayer.MySql => nameof(DbPoolServiceConfiguration.MySql),
         SqlLayer.MsSql => nameof(DbPoolServiceConfiguration.MicrosoftSql),
         _ => throw new ArgumentOutOfRangeException()
      }] = MasterConnectionString
   });

   ///<summary>Registers the provider of this engine with <paramref name="registrar"/>, whose pools then reserve from the DbPool service.</summary>
   internal IComponentRegistrar RegisterTheProvider(IComponentRegistrar registrar) => _layer switch
   {
      SqlLayer.PgSql => registrar.PgSqlDbPoolSqlLayer(),
      SqlLayer.MySql => registrar.MySqlDbPoolSqlLayer(),
      SqlLayer.MsSql => registrar.MsSqlDbPoolSqlLayer(),
      _ => throw new ArgumentOutOfRangeException()
   };

   internal DbConnection ConnectionTo(string connectionString) => _layer switch
   {
      SqlLayer.PgSql => new NpgsqlConnection(connectionString),
      SqlLayer.MySql => new MySqlConnection(connectionString),
      SqlLayer.MsSql => new SqlConnection(connectionString),
      _ => throw new ArgumentOutOfRangeException()
   };

   ///<summary>The name of the database <paramref name="connectionString"/> connects to.</summary>
   internal string DatabaseNamed(string connectionString)
   {
      using var connection = ConnectionTo(connectionString);
      return connection.Database;
   }

   internal async Task CreateTableAsync(string connectionString, string table) => await ExecuteAsync(connectionString, StatementCreating(table));

   ///<summary>The statement that creates <paramref name="table"/>, with one column, <c>id</c>.</summary>
   internal static string StatementCreating(string table) => $"CREATE TABLE {table} (id int)";

   ///<summary>Adds a row to <paramref name="table"/>, which <see cref="StatementCreating"/> created.</summary>
   internal async Task InsertARowIntoAsync(string connectionString, string table) => await ExecuteAsync(connectionString, $"INSERT INTO {table} (id) VALUES (1)");

   ///<summary>What identifies <paramref name="table"/> in its database's catalog, which a table created anew under the same name after this<br/>
   /// returns doesn't keep: its object id on PostgreSQL and SQL Server, the second it was created in on MySQL.</summary>
   ///<remarks>MySQL's table id is in <c>information_schema.INNODB_TABLES</c>, which a query reads whole, for every database of the instance:<br/>
   /// in a full test run it waited past its 30-second timeout behind the other pools' creating and dropping of tables. Its creation time is<br/>
   /// read for this table alone, and is a whole second: so that a table created anew is created in a later second, this returns once the<br/>
   /// server's clock has passed the second of the creation.</remarks>
   internal async Task<string> IdentityOfAsync(string connectionString, string table)
   {
      await using var connection = ConnectionTo(connectionString);
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      if(_layer == SqlLayer.MySql) return await CreationSecondOfAsync();
      command.CommandText = _layer switch
      {
         SqlLayer.PgSql => $"SELECT '{table}'::regclass::oid",
         SqlLayer.MsSql => $"SELECT OBJECT_ID('{table}')",
         _ => throw new ArgumentOutOfRangeException()
      };
      return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture)!;

      async Task<string> CreationSecondOfAsync()
      {
         command.CommandText = $"SELECT CREATE_TIME, CREATE_TIME = NOW() FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = '{table}'";
         await using var reader = await command.ExecuteReaderAsync();
         Assert.True(await reader.ReadAsync(), $"The database has no table {table}.");
         var created = reader.GetDateTime(0).ToString("O", System.Globalization.CultureInfo.InvariantCulture);
         if(reader.GetBoolean(1)) await Task.Delay(TimeSpan.FromSeconds(1));
         return created;
      }
   }

   ///<summary>How many rows <paramref name="table"/> holds.</summary>
   internal async Task<long> RowsInAsync(string connectionString, string table)
   {
      await using var connection = ConnectionTo(connectionString);
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = $"SELECT COUNT(*) FROM {table}";
      return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
   }

   ///<summary>Whether the database <paramref name="connectionString"/> connects to has a table named <paramref name="table"/>.</summary>
   internal async Task<bool> HasTableAsync(string connectionString, string table)
   {
      await using var connection = ConnectionTo(connectionString);
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = _layer switch
      {
         SqlLayer.MySql => $"SELECT COUNT(*) FROM information_schema.tables WHERE table_schema = DATABASE() AND table_name = '{table}'",
         _ => $"SELECT COUNT(*) FROM information_schema.tables WHERE table_name = '{table}'"
      };
      return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) != 0;
   }

   ///<summary>How long a drop of a database may take: PostgreSQL's <c>DROP DATABASE</c> waits for a checkpoint of the whole server, and on<br/>
   /// threadripper, while a test suite ran, one took nearly six minutes, most of it syncing 122,659 files.</summary>
   static readonly TimeSpan PatienceWithADrop = TimeSpan.FromMinutes(10);

   static async Task ExecuteAsync(DbConnection connection, string sql, TimeSpan? patience = null)
   {
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = sql;
      if(patience is {} timeout) command.CommandTimeout = (int)timeout.TotalSeconds;
      await command.ExecuteNonQueryAsync();
   }

   async Task ExecuteAsync(string connectionString, string sql)
   {
      await using var connection = ConnectionTo(connectionString);
      await ExecuteAsync(connection, sql);
   }

   ///<summary>An unpooled connection to the master database, which a specification observes the instance through.</summary>
   internal DbConnection ConnectionToTheMasterDatabase() => _layer switch
   {
      SqlLayer.PgSql => new NpgsqlConnection(new NpgsqlConnectionStringBuilder(MasterConnectionString) { Pooling = false }.ConnectionString),
      SqlLayer.MySql => new MySqlConnection(new MySqlConnectionStringBuilder(MasterConnectionString) { Pooling = false }.ConnectionString),
      SqlLayer.MsSql => new SqlConnection(new SqlConnectionStringBuilder(MasterConnectionString) { Pooling = false }.ConnectionString),
      _ => throw new ArgumentOutOfRangeException()
   };

   ///<summary>The names of the databases on the instance whose names start with <paramref name="prefix"/>.</summary>
   internal async Task<IReadOnlyList<string>> DatabasesNamedStartingWithAsync(string prefix)
   {
      await using var connection = ConnectionToTheMasterDatabase();
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = _layer switch
      {
         SqlLayer.PgSql => "SELECT datname FROM pg_database",
         SqlLayer.MySql => "SELECT SCHEMA_NAME FROM information_schema.SCHEMATA",
         SqlLayer.MsSql => "SELECT name FROM sys.databases",
         _ => throw new ArgumentOutOfRangeException()
      };
      await using var reader = await command.ExecuteReaderAsync();
      var names = new List<string>();
      while(await reader.ReadAsync()) names.Add(reader.GetString(0));
      return [..names.Where(name => name.StartsWith(prefix, StringComparison.Ordinal))];
   }

   ///<summary>Inserts a row into <paramref name="table"/> of the database <paramref name="connectionString"/> connects to, on a connection of its<br/>
   /// own, in a transaction left open: until the returned <see cref="OpenTransaction"/> is disposed, its locks keep a drop of the table, or of<br/>
   /// its database, waiting.</summary>
   internal async Task<OpenTransaction> OpenTransactionHoldingALockOnAsync(string connectionString, string table)
   {
      var connection = _layer switch
      {
         SqlLayer.PgSql => (DbConnection)new NpgsqlConnection(new NpgsqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString),
         SqlLayer.MySql => new MySqlConnection(new MySqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString),
         SqlLayer.MsSql => new SqlConnection(new SqlConnectionStringBuilder(connectionString) { Pooling = false }.ConnectionString),
         _ => throw new ArgumentOutOfRangeException()
      };
      await connection.OpenAsync();
      var transaction = await connection.BeginTransactionAsync();
      await using var command = connection.CreateCommand();
      command.Transaction = transaction;
      command.CommandText = $"INSERT INTO {table} (id) VALUES (1)";
      await command.ExecuteNonQueryAsync();
      return new OpenTransaction(connection, transaction);
   }

   ///<summary>The session of the connection that holds the lock of the service with the pool name <paramref name="poolName"/> on the instance,<br/>
   /// its ownership connection, which goes by the lock's name, followed by the service's machine and process: null while none holds it.</summary>
   internal async Task<SqlSession?> SessionHoldingTheLockOfAsync(string poolName)
   {
      var lockName = $"Compze.DbPool:{poolName}";
      await using var connection = ConnectionToTheMasterDatabase();
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = _layer switch
      {
         SqlLayer.PgSql => $"SELECT activity.pid, CAST(activity.backend_start AS text) FROM pg_stat_activity activity JOIN pg_locks locks ON locks.pid = activity.pid WHERE locks.locktype = 'advisory' AND locks.granted AND activity.application_name LIKE '{lockName} on %'",
         SqlLayer.MySql => $"SELECT IS_USED_LOCK('{lockName}'), ''", //MySQL never gives a later connection the id of an earlier one.
         SqlLayer.MsSql => $"SELECT sessions.session_id, CONVERT(varchar(30), sessions.login_time, 126) FROM sys.dm_exec_sessions sessions WHERE sessions.program_name LIKE '{lockName} on %' AND EXISTS (SELECT 1 FROM sys.dm_tran_locks locks WHERE locks.request_session_id = sessions.session_id AND locks.resource_type = 'APPLICATION' AND locks.request_status = 'GRANT')",
         _ => throw new ArgumentOutOfRangeException()
      };
      await using var reader = await command.ExecuteReaderAsync();
      if(!await reader.ReadAsync() || await reader.IsDBNullAsync(0)) return null;
      return new SqlSession(Convert.ToInt64(reader.GetValue(0), System.Globalization.CultureInfo.InvariantCulture), reader.GetString(1));
   }

   ///<summary>How many sessions of the DbPool service, those of its connections but the ownership connection, are connected to<br/>
   /// <paramref name="databaseName"/>.</summary>
   internal async Task<long> NumberOfTheServicesSessionsConnectedToAsync(string databaseName)
   {
      await using var connection = ConnectionToTheMasterDatabase();
      await connection.OpenAsync();
      await using var command = connection.CreateCommand();
      command.CommandText = _layer switch
      {
         SqlLayer.PgSql => $"SELECT count(*) FROM pg_stat_activity WHERE datname = '{databaseName}' AND application_name = 'Compze.DbPool.Service'",
         SqlLayer.MySql => $"""
                            SELECT COUNT(*) FROM information_schema.PROCESSLIST processes
                            JOIN performance_schema.session_connect_attrs attributes ON attributes.PROCESSLIST_ID = processes.ID AND attributes.ATTR_NAME = 'program_name'
                            WHERE processes.DB = '{databaseName}' AND attributes.ATTR_VALUE = 'Compze.DbPool.Service'
                            """,
         SqlLayer.MsSql => $"SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE database_id = DB_ID('{databaseName}') AND program_name = 'Compze.DbPool.Service'",
         _ => throw new ArgumentOutOfRangeException()
      };
      return Convert.ToInt64(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture);
   }

   ///<summary>Has the SQL server end <paramref name="session"/>, and with it the connection whose session it is.</summary>
   internal async Task EndAsync(SqlSession session) => await ExecuteOnTheMasterDatabaseAsync(_layer switch
   {
      SqlLayer.PgSql => $"SELECT pg_terminate_backend({session.Id})",
      SqlLayer.MySql or SqlLayer.MsSql => $"KILL {session.Id}",
      _ => throw new ArgumentOutOfRangeException()
   });

   ///<summary>Drops the databases a service with the pool name <paramref name="poolName"/> left on the instance, with whoever is connected<br/>
   /// to them.</summary>
   internal async Task DropEverythingOfThePoolAsync(string poolName)
   {
      NpgsqlConnection.ClearAllPools();
      await MySqlConnection.ClearAllPoolsAsync();
      SqlConnection.ClearAllPools();
      foreach(var database in await DatabasesNamedStartingWithAsync($"{poolName}_"))
         await ExecuteOnTheMasterDatabaseAsync(_layer switch
         {
            SqlLayer.PgSql => $"DROP DATABASE IF EXISTS {database} WITH (FORCE)",
            SqlLayer.MySql => $"DROP DATABASE IF EXISTS {database}",
            SqlLayer.MsSql => $"ALTER DATABASE [{database}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{database}]",
            _ => throw new ArgumentOutOfRangeException()
         }, PatienceWithADrop);
   }

   async Task ExecuteOnTheMasterDatabaseAsync(string sql, TimeSpan? patience = null)
   {
      await using var connection = ConnectionToTheMasterDatabase();
      await ExecuteAsync(connection, sql, patience);
   }
}
