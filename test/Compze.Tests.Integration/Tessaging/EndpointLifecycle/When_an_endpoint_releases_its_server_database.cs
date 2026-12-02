using System.Data.Common;
using Compze.Abstractions.Configuration;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers.Interning;
using Microsoft.Data.SqlClient;
using MySqlConnector;
using Npgsql;
using Xunit;

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

public class When_an_endpoint_releases_its_server_database : UniversalTestBase
{
   [PCT] public async Task the_database_can_be_dropped_and_a_new_endpoint_works_on_its_replacement()
   {
      Assert.SkipWhen(TestEnv.SqlLayer is SqlLayer.Sqlite or SqlLayer.SqliteMemory, "DROP DATABASE applies to database servers.");

      var poolBuilder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      poolBuilder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var poolContainer = poolBuilder.Build();
      var reservedDatabase = poolContainer.Resolve<DbPool.DbPool>().ConnectionStringFor("database administration");
      using var database = new ServerDatabase(reservedDatabase);
      await using var endpointRoot = database.BuildEndpointRoot();
      try
      {
         database.Create();
         await using(var firstHost = CurrentTestsEndpointHost.Create(endpointRoot))
         {
            var firstEndpoint = firstHost.RegisterEndpoint(new EndpointDeclaration());
            await firstHost.StartAsync();
            InternTypeAndReadItBack(firstEndpoint);
            await firstEndpoint.DisposeAsync();
            database.Drop();
         }

         database.Create();
         await using var nextHost = CurrentTestsEndpointHost.Create(endpointRoot);
         var nextEndpoint = nextHost.RegisterEndpoint(new EndpointDeclaration());
         await nextHost.StartAsync();
         InternTypeAndReadItBack(nextEndpoint).Must().Be(typeof(CQRS.UserRegistered));
      }
      finally
      {
         database.DropIfItExists();
      }
   }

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
   /// a database previously released to the shared <see cref="DbPool.DbPool"/>, so the reservation only locates the server.</summary>
   sealed class ServerDatabase : IDisposable
   {
      readonly string _name = $"disposal_{Guid.NewGuid():N}";
      readonly string _connectionString;
      readonly DbConnection _administrator;

      readonly System.Collections.Concurrent.ConcurrentDictionary<int, (string owner, System.Net.Sockets.SafeSocketHandle socket, object physical)> _physical = new();

      void RememberPhysicalConnection(MySqlConnection connection)
      {
         var settings = new MySqlConnectionStringBuilder(connection.ConnectionString);
         var physical = typeof(MySqlConnection).GetProperty("Session", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(connection)!;
         var socket = (System.Net.Sockets.Socket)physical.GetType().GetField("m_socket", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(physical)!;
         _physical[connection.ServerThread] = (settings.Pooling ? string.IsNullOrEmpty(settings.ApplicationName) ? "main pool" : settings.ApplicationName : "unpooled process lock", socket.SafeHandle, physical);
      }

      internal ServerDatabase(string reservedDatabase)
      {
         if(TestEnv.SqlLayer == SqlLayer.MySql) AppContext.SetData("Physical connections of " + _name, (Action<MySqlConnection>)RememberPhysicalConnection);
         DbProviderFactory driver = TestEnv.SqlLayer switch
         {
            SqlLayer.MsSql => SqlClientFactory.Instance,
            SqlLayer.PgSql => NpgsqlFactory.Instance,
            SqlLayer.MySql => MySqlConnectorFactory.Instance,
            _ => throw new ArgumentOutOfRangeException(nameof(SqlLayer), TestEnv.SqlLayer, null)
         };
         var settings = driver.CreateConnectionStringBuilder()!;
         settings.ConnectionString = reservedDatabase;
         settings["Database"] = _name;
         _connectionString = settings.ConnectionString;

         settings.ConnectionString = reservedDatabase;
         settings["Pooling"] = false;
         _administrator = driver.CreateConnection()!;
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

      internal void Drop()
      {
         //MySQL accepts DROP DATABASE while connections still have it selected.
         if(TestEnv.SqlLayer == SqlLayer.MySql)
         {
            var closedBeforeQuery = _physical.Where(entry => entry.Value.socket.IsClosed).Select(entry => entry.Key).ToArray();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            var query = $"SELECT GROUP_CONCAT(CONCAT_WS('/',ID,COMMAND,STATE) ORDER BY ID) FROM information_schema.processlist WHERE db = '{_name}'";
            var rows = Execute(query);
            if(rows != DBNull.Value)
            {
               var observations = new List<string> { $"{timer.Elapsed.TotalMilliseconds:F3} ms rows={rows}" };
               while(timer.Elapsed < TimeSpan.FromSeconds(2))
               {
                  var again = Execute(query);
                  if(!Equals(again, rows)) observations.Add($"{timer.Elapsed.TotalMilliseconds:F3} ms rows={again}");
                  rows = again;
                  if(rows == DBNull.Value) break;
               }
               string State(object physical) => physical.GetType().GetField("m_state", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(physical)!.ToString()!;
               throw new Exception($"Database {_name} had {string.Join(", ", observations)}. Client handles closed BEFORE first query: {string.Join(", ", closedBeforeQuery)}. Physical connections: {string.Join(", ", _physical.Select(p => $"{p.Key}/{p.Value.owner}/{State(p.Value.physical)}"))}");
            }
         }
         Execute($"DROP DATABASE {_name}");
      }

      internal void DropIfItExists() => Execute($"DROP DATABASE IF EXISTS {_name}");

      object? Execute(string sql)
      {
         using var command = _administrator.CreateCommand();
         command.CommandText = sql;
         return command.ExecuteScalar();
      }

      public void Dispose() => _administrator.Dispose();
   }
}
