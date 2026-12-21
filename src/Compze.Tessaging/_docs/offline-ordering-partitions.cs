// ReSharper disable All

using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers.DependencyInjection;
using Compze.Tessaging.Documentation.DeclaringEndpoints;
using Compze.UnitOfWork;

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Documentation.OfflineOrderingPartitions;

interface IMessageTevent : IExactlyOnceTevent
{
   Guid RecipientId { get; }
}

interface IRecipientTevent : IExactlyOnceTevent
{
   Guid RecipientId { get; }

   interface WentAway : IRecipientTevent;
   interface CameBack : IRecipientTevent;
}

///<summary>The application's own record of the recipients who are away.</summary>
interface IAwayRecipients
{
   IReadOnlyList<Guid> GetAllIds();
}

#region taking_partitions_offline
class DeliveryEndpoint : ExactlyOnceEndpointDeclaration<DeliveryEndpoint>, IEndpointIdentity
{
   public static string Name => "Delivery";
   public static EndpointId Id { get; } = new(Guid.Parse("5A1C7E39-2B84-4D6F-9E03-C8F47B2D15A6"));

   //Each recipient's messages are handled one at a time, in order. The partitioner returns null for the tevents about where a recipient is: they
   //are in no partition, so they are handled while the recipient's partition is offline.
   protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint
      .PartitionHandlingOrderBy(tessage => tessage is IMessageTevent message ? message.RecipientId : null)
      //Compze does not store which partitions are offline. The application takes them offline when it claims the endpoint.
      .OnClaimed((resolver, _) =>
      {
         var partitions = resolver.Resolve<IOrderingPartitions>();
         foreach(var recipient in resolver.Resolve<IAwayRecipients>().GetAllIds()) partitions.TakeOffline(recipient);
         return Task.CompletedTask;
      });

   protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar registrar) => registrar
      .ForTevent((IRecipientTevent.WentAway away, IUnitOfWorkResolver unitOfWork) =>
         unitOfWork.OnCommittedSuccessfully(() => unitOfWork.Resolve<IOrderingPartitions>().TakeOffline(away.RecipientId)))
      .ForTevent((IRecipientTevent.CameBack back, IUnitOfWorkResolver unitOfWork) =>
         unitOfWork.OnCommittedSuccessfully(() => unitOfWork.Resolve<IOrderingPartitions>().BringOnline(back.RecipientId)));

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<RegisterAccountTommand>();
}
#endregion
