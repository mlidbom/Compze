using System.Data.Common;
using Compze.Abstractions.Configuration;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Xunit;
using System.Diagnostics;

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

public class When_an_endpoint_releases_its_server_database : UniversalTestBase
{
   ServerDatabase? _database;

   [PCT] public async Task the_database_can_be_dropped_and_a_new_endpoint_works_on_its_replacement()
   {
      _database = new ServerDatabase();

      await using var endpointRoot = _database.BuildEndpointRoot();
      _database.Create();
      await using(var firstHost = CurrentTestsEndpointHost.Create(endpointRoot))
      {
         var firstEndpoint = firstHost.RegisterEndpoint(new EndpointDeclaration());
         await firstHost.StartAsync();
         InternTypeAndReadItBack(firstEndpoint);
         await firstEndpoint.DisposeAsync();
         await _database.DropAsync();
      }

      _database.Create();
      await using var nextHost = CurrentTestsEndpointHost.Create(endpointRoot);
      var nextEndpoint = nextHost.RegisterEndpoint(new EndpointDeclaration());
      await nextHost.StartAsync();
      InternTypeAndReadItBack(nextEndpoint).Must().Be(typeof(CQRS.UserRegistered));
   }

   protected override void DisposeInternal() => _database?.Dispose();

   static Type InternTypeAndReadItBack(ExactlyOnceEndpoint endpoint)
   {
      var interner = endpoint.ServiceLocator.Resolve<ITypeIdInterner>();
      var typeId = endpoint.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(CQRS.UserRegistered));
      return interner.GetTypeId(interner.GetOrInternId(typeId)).Type;
   }

   sealed class EndpointDeclaration : ExactlyOnceEndpointDeclaration<EndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "DatabaseRecreation";
      public static EndpointId Id { get; } = new(Guid.Parse("9506388e-198a-43aa-8bbf-6e8bebc7e902"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   ///<summary>An application's own database, with a login of its own, created for this case on the server of a database the test's DbPool<br/>
   /// lends, through a session on that database, whose login may create databases and logins. The DbPool tells no connection string, so the<br/>
   /// application's is that session's, which its driver shows without the password, with the database and the login of its own.</summary>
   ///<remarks>Other test processes may still have idle connections to a database previously released to the shared <see cref="IDbPool"/>, so<br/>
   /// the reservation only locates the server.</remarks>
   sealed class ServerDatabase : IDisposable
   {
      ///<summary>How long the administrator's database is reserved: for the whole case, as its session is, and PostgreSQL's DROP DATABASE may take<br/>
      /// up to the 180 s the commands allow, twice, the tested drop and the cleanup's.</summary>
      static readonly TimeSpan AdministrationReservation = TimeSpan.FromMinutes(10);

      ///<summary>The name of the database and of its login: short, as a MySQL user's name has at most 32 characters.</summary>
      readonly string _name = $"disposal_{Guid.NewGuid().ToString("N")[..16]}";
      readonly string _password = $"Compze!1{Guid.NewGuid():N}";
      readonly IDependencyInjectionContainer _pool;
      readonly DbConnection _administrator;
      readonly string _connectionString;

      internal ServerDatabase()
      {
         var poolBuilder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         poolBuilder.Registrar.CurrentTestsDbPoolIfNotCloneContainer(AdministrationReservation);
         _pool = poolBuilder.Build();
         _administrator = _pool.Resolve<IDbPool>().DatabaseFor("database administration").OpenASessionOfItsOwn();
         _connectionString = WithTheDefaultsOfAnApplicationsConnections(_administrator switch
         {
            SqlConnection sqlServer => new SqlConnectionStringBuilder(sqlServer.ConnectionString) { InitialCatalog = _name, UserID = _name, Password = _password, IntegratedSecurity = false },
            NpgsqlConnection postgreSql => new NpgsqlConnectionStringBuilder(postgreSql.ConnectionString) { Database = _name, Username = _name, Password = _password },
            MySqlConnection mySql => new MySqlConnectionStringBuilder(mySql.ConnectionString) { Database = _name, UserID = _name, Password = _password },
            _ => throw new InvalidOperationException($"{_administrator.GetType()} is no connection to a database server.")
         });
         Execute(TestEnv.SqlLayer.ValueFor(msSql: $"CREATE LOGIN [{_name}] WITH PASSWORD = '{_password}', CHECK_POLICY = OFF",
                                           pgSql: $"CREATE ROLE {_name} LOGIN PASSWORD '{_password}'",
                                           mySql: $"CREATE USER '{_name}'@'%' IDENTIFIED BY '{_password}'"));

         //The administrator's session is one of its own, unpooled and enlisting in nothing: the application's connections are pooled.
         static string WithTheDefaultsOfAnApplicationsConnections(DbConnectionStringBuilder settings)
         {
            foreach(var keyword in new[] { "Pooling", "Enlist", "Auto Enlist" })
               if(settings.ContainsKey(keyword)) settings.Remove(keyword);
            return settings.ConnectionString;
         }
      }

      internal IDependencyInjectionContainer BuildEndpointRoot()
      {
         var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
         builder.Registrar.CurrentTestsSerializersIfNotClonedContainer()
                .Register(Singleton.For<IConfigurationParameterProvider>().Instance(new EndpointDatabaseConfiguration(_connectionString)));
         return builder.Build();
      }

      sealed class EndpointDatabaseConfiguration(string connectionString) : IConfigurationParameterProvider
      {
         readonly string _connectionString = connectionString;
         public string GetString(string parameterName, string? valueIfMissing = null) =>
            parameterName == EndpointDeclaration.Id.ToString() ? _connectionString : throw new ArgumentOutOfRangeException(nameof(parameterName));
      }

      ///<summary>Creates the database, owned by its login.</summary>
      internal void Create()
      {
         switch(TestEnv.SqlLayer)
         {
            case SqlLayer.MsSql:
               Execute($"CREATE DATABASE {_name}");
               Execute($"ALTER DATABASE {_name} SET READ_COMMITTED_SNAPSHOT ON");
               Execute($"ALTER AUTHORIZATION ON DATABASE::{_name} TO [{_name}]");
               break;
            case SqlLayer.PgSql:
               Execute($"CREATE DATABASE {_name} OWNER {_name}");
               break;
            case SqlLayer.MySql:
               Execute($"CREATE DATABASE {_name}");
               Execute($"GRANT ALL ON {_name}.* TO '{_name}'@'%'");
               break;
            default:
               throw new UnreachableException($"{TestEnv.SqlLayer} is not a {nameof(SqlLayer)}.");
         }
      }

      internal async Task DropAsync()
      {
         //MySQL accepts DROP DATABASE with connections still present. MySqlConnector closes its socket after sending
         //COM_QUIT, so the server can still list that connection when endpoint disposal returns.
         if(TestEnv.SqlLayer == SqlLayer.MySql)
            await _name.PollAwaitAsync(name => CountMySqlConnectionsTo(name) == 0, pollInterval: PollingInterval.Milliseconds(10), timeout: WaitTimeout.Seconds(5));
         Execute($"DROP DATABASE {_name}");
      }

      long CountMySqlConnectionsTo(string databaseName) =>
         (long)Execute($"SELECT COUNT(*) FROM information_schema.processlist WHERE db = '{databaseName}'")!;

      object? Execute(string sql)
      {
         using var command = _administrator.CreateCommand();
         command.CommandText = sql;
         //PostgreSQL's DROP DATABASE waits for an immediate checkpoint of the whole cluster. In a full test run
         //one took 64 seconds, 59 of them syncing 8,238 files. Allow that work on both the tested drop and cleanup.
         command.CommandTimeout = 180;
         return command.ExecuteScalar();
      }

      public void Dispose()
      {
         using(_pool)
         using(_administrator)
         {
            Execute($"DROP DATABASE IF EXISTS {_name}");
            Execute(TestEnv.SqlLayer.ValueFor(msSql: $"DROP LOGIN [{_name}]",
                                              pgSql: $"DROP ROLE {_name}",
                                              mySql: $"DROP USER '{_name}'@'%'"));
         }
      }
   }
}
