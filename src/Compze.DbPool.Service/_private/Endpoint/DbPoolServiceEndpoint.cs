using Compze.DbPool.Service._private.Instances;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.DbPool.Service._private.Endpoint;

///<summary>The DbPool service's endpoint: it answers the tommands of the pools on the network, which open a pool, reserve a database and<br/>
/// return a pool, by handing them to the <see cref="OwnedSqlInstances"/>. It keeps nothing itself, so it is a best-effort endpoint.</summary>
sealed class DbPoolServiceEndpoint : BestEffortEndpointDeclaration<DbPoolServiceEndpoint>, IEndpointIdentity
{
   public static string Name => "Compze.DbPool.Service";
   public static EndpointId Id { get; } = new(Guid.Parse("6d3f2b8a-0c47-4e91-b5a6-29e1f7d4c803"));

   readonly OwnedSqlInstances _instances;

   internal DbPoolServiceEndpoint(OwnedSqlInstances instances) => _instances = instances;

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireMappedTypesFromAssemblyContaining<OpenPool>();

   protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
     .ForTommand<OpenPool, PoolOpened>((tommand, _) => _instances.OpenPoolAsync(tommand))
     .ForTommand<ReserveDatabase, DatabaseReserved>((tommand, _) => _instances.ReserveAsync(tommand))
     .ForTommand<ReserveDatabaseWithSchema, DatabaseReserved>((tommand, _) => _instances.ReserveAsync(tommand))
     .ForTommand<ReturnPool, PoolReturned>((tommand, _) => _instances.ReturnAsync(tommand));
}
