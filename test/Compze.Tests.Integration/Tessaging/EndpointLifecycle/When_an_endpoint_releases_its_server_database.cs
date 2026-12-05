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
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Xunit;

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

public class When_an_endpoint_releases_its_server_database : UniversalTestBase
{
   ServerDatabase? _database;

   [PCT] public async Task the_database_can_be_dropped_and_a_new_endpoint_works_on_its_replacement()
   {
      Assert.SkipWhen(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory, "DROP DATABASE applies to database servers.");

      var poolBuilder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      poolBuilder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using(var poolContainer = poolBuilder.Build())
      {
         var reservedDatabase = await poolContainer.Resolve<DbPool.IDbPool>().ConnectionStringForAsync("database administration");
         _database = new ServerDatabase(reservedDatabase);
      }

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

   ///<summary>A database created exclusively for this case. Other test processes may still have idle connections to
   /// a database previously released to the shared <see cref="IDbPool"/>, so the reservation only locates the server.</summary>
   sealed class ServerDatabase : IDisposable
   {
      readonly string _name = $"disposal_{Guid.NewGuid():N}";
      readonly string _connectionString;
      readonly DbConnection _administrator;

      internal ServerDatabase(string reservedDatabase)
      {
         (DbProviderFactory Driver, string AdministrationDatabase) server = TestEnv.SqlLayer switch
         {
            SqlLayer.MsSql => (SqlClientFactory.Instance, "master"),
            SqlLayer.PgSql => (NpgsqlFactory.Instance, "postgres"),
            SqlLayer.MySql => (MySqlConnectorFactory.Instance, "mysql"),
            _ => throw new ArgumentOutOfRangeException(nameof(SqlLayer), TestEnv.SqlLayer, null)
         };
         var settings = server.Driver.CreateConnectionStringBuilder()!;
         settings.ConnectionString = reservedDatabase;
         settings["Database"] = _name;
         _connectionString = settings.ConnectionString;

         settings["Database"] = server.AdministrationDatabase;
         settings["Pooling"] = false;
         //PostgreSQL's DROP DATABASE waits for an immediate checkpoint of the whole cluster. In a full test run
         //one took 64 seconds, 59 of them syncing 8,238 files. Allow that work on both the tested drop and cleanup.
         if(settings is NpgsqlConnectionStringBuilder postgres) postgres.CommandTimeout = 180;
         _administrator = server.Driver.CreateConnection()!;
         _administrator.ConnectionString = settings.ConnectionString;
         _administrator.Open();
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

      internal void Create()
      {
         Execute($"CREATE DATABASE {_name}");
         if(TestEnv.SqlLayer == SqlLayer.MsSql) Execute($"ALTER DATABASE {_name} SET READ_COMMITTED_SNAPSHOT ON");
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
         return command.ExecuteScalar();
      }

      public void Dispose()
      {
         using(_administrator) Execute($"DROP DATABASE IF EXISTS {_name}");
      }
   }
}
