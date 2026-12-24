using Compze.DbPool;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Sql.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Matrix;

namespace Compze.Tests.Common.Matrix;

///<summary>A <see cref="MatrixEndpointHost"/> whose exactly-once endpoints may store in a document db and a tevent store in their domain databases.</summary>
public static class MatrixStoreEndpointHost
{
   ///<inheritdoc cref="MatrixEndpointHost.Create(TestDatabaseSchemas, CommitDurability, Action{IComponentRegistrar})"/>
   public static TestingEndpointHost Create(TestDatabaseSchemas schemas = TestDatabaseSchemas.CreatedByPool, CommitDurability durability = CommitDurability.Fastest) =>
      MatrixEndpointHost.Create(schemas, durability, GetStoreSqlLayersRegistration());

   ///<inheritdoc cref="MatrixEndpointHost.Create(IDependencyInjectionContainer, Action{IComponentRegistrar})"/>
   public static TestingEndpointHost Create(IDependencyInjectionContainer rootContainer) =>
      MatrixEndpointHost.Create(rootContainer, GetStoreSqlLayersRegistration());

   ///<summary>The environment of an endpoint of <paramref name="host"/> that joins the domain database <paramref name="databaseName"/>.</summary>
   public static IEndpointEnvironment CreateNamedDatabaseEnvironment(TestingEndpointHost host, string databaseName) =>
      new NamedDomainDatabaseEnvironment(host.Environment, databaseName, GetStoreSqlLayersRegistration());

   static Action<IComponentRegistrar> GetStoreSqlLayersRegistration()
   {
      var layer = TestEnv.SqlLayer;
      return registrar => layer.RegisterStoreSqlLayers(registrar);
   }
}
