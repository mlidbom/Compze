using Compze.Tests.Infrastructure.Matrix;
using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Internals.Testing;
using Compze.Sql.Testing;

namespace Compze.Tessaging.Tests.Infrastructure.Matrix;

///<summary>Captures the active matrix case when the host is created. Endpoints built later use the same choices.</summary>
public static class MatrixEndpointHost
{
   ///<summary>Builds and owns a root configured for every endpoint of this matrix case.</summary>
   ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does: the<br/>
   /// specifications of production's schema creation do the latter.</param>
   ///<param name="durability">Whether a commit to the endpoints' databases returns before or after the server has it on disk: as the server<br/>
   /// is set up unless given. A performance test requests <see cref="PerformanceTestDatabases.CommitDurability"/>.</param>
   ///<param name="registerFurtherSqlLayers">Registers the sql layers of what else the endpoints use their domain databases for, such as stores.</param>
   public static TestingEndpointHost Create(TestDatabaseSchemas schemas = TestDatabaseSchemas.CreatedByPool, CommitDurability durability = CommitDurability.Fastest, Action<IComponentRegistrar>? registerFurtherSqlLayers = null)
   {
      var (sqlLayer, transport) = (TestEnv.SqlLayer, TestEnv.Transport);
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      sqlLayer.RegisterDbPool(builder.Registrar, schemas, durability: durability);
      return TestingEndpointHost.Create(builder, registrar => transport.RegisterEndpointTransport(registrar), GetPersistenceConfiguration(sqlLayer, registerFurtherSqlLayers));
   }

   ///<summary>Reuses a caller-owned root across hosts with the active row's transport and persistence.</summary>
   ///<param name="rootContainer">The root, whose owner disposes it.</param>
   ///<param name="registerFurtherSqlLayers">Registers the sql layers of what else the endpoints use their domain databases for, such as stores.</param>
   public static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer, Action<IComponentRegistrar>? registerFurtherSqlLayers = null)
   {
      var transport = TestEnv.Transport;
      return TestingEndpointHost.Create(rootContainer, registrar => transport.RegisterEndpointTransport(registrar), GetPersistenceConfiguration(TestEnv.SqlLayer, registerFurtherSqlLayers));
   }

   static Action<ExactlyOnceEndpointBuilder> GetPersistenceConfiguration(SqlLayer layer, Action<IComponentRegistrar>? registerFurtherSqlLayers) =>
      TestingEndpointHost.UseDatabasePerEndpointId((registrar, name) => layer.DeclareDatabase(registrar, name),
                                                   registrar =>
                                                   {
                                                      layer.RegisterTessagingSqlLayer(registrar);
                                                      registerFurtherSqlLayers?.Invoke(registrar);
                                                      return registrar;
                                                   });
}
