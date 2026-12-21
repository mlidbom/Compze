// ReSharper disable All

using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Tessaging.Documentation.DeclaringEndpoints;

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Documentation.OrderingPartitions;

interface IOrderTevent : IExactlyOnceTevent
{
   Guid OrderId { get; }
}

interface IPriceListReplaced : IExactlyOnceTevent;

#region declaring_an_ordering_partitioner
class OrderReadModelEndpoint : ExactlyOnceEndpointDeclaration<OrderReadModelEndpoint>, IEndpointIdentity
{
   public static string Name => "OrderReadModel";
   public static EndpointId Id { get; } = new(Guid.Parse("8B3E5D21-6C4F-4A97-B1E0-2D7F9A6C3E58"));

   //Each order's tevents are handled one at a time, in the order they arrived, and different orders' at the same time.
   //For every other ordered tessage, such as a replaced price list, which changes how every order is priced, it returns
   //null: such a tessage is ordered among all the others.
   protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.PartitionHandlingOrderBy(tessage => tessage switch
   {
      IOrderTevent tevent => tevent.OrderId,
      _                   => null
   });

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<RegisterAccountTommand>();
}
#endregion
