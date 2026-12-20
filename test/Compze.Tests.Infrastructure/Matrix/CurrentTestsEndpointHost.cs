using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Sql.Testing;

namespace Compze.Tests.Infrastructure.Matrix;

///<summary>Captures the active matrix case when the host is created. Endpoints built later use the same choices.</summary>
public static class CurrentTestsEndpointHost
{
   //review-naming: CurrentTestsEndpointHost composes the testing host for one matrix case.
   ///<summary>Builds and owns a root configured for every endpoint of this matrix case.</summary>
   ///<param name="schemas">Whether the pool sets the databases' schemas up, or leaves them to their users, as production does: the<br/>
   /// specifications of production's schema creation do the latter.</param>
   ///<param name="durability">Whether a commit to the endpoints' databases returns before or after the server has it on disk: as the server<br/>
   /// is set up unless given. A performance test asks for <see cref="PerformanceTestDatabases.CommitDurability"/>.</param>
   ///<param name="reservationLength">How long each of the pool's reservations lasts: the pool's default when null.</param>
   public static TestingEndpointHost Create(TestDatabaseSchemas schemas = TestDatabaseSchemas.SetUpByThePool, CommitDurability durability = CommitDurability.Fastest, TimeSpan? reservationLength = null)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      var builder = components.DiContainer.CreateTestingContainerBuilder();
      components.SqlLayer.RegisterDbPool(builder.Registrar, schemas, reservationLength, durability);
      return TestingEndpointHost.Create(builder, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   ///<summary>Reuses a caller-owned root across hosts with the active row's transport and persistence.</summary>
   public static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer)
   {
      var components = TestCasePluggableComponentsExtractor.ToPluggableComponents();
      return TestingEndpointHost.Create(rootContainer, registrar => components.Transport.RegisterEndpointTransport(registrar), PersistenceFor(components.SqlLayer));
   }

   static Action<ExactlyOnceEndpointBuilder> PersistenceFor(SqlLayer layer) =>
      TestingEndpointHost.DatabaseByEndpointId((registrar, name) => layer.DeclareDatabase(registrar, name),
                                                   registrar => layer.RegisterEndpointLayers(registrar));
}
