using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>A private obligation of the publisher's inbox. Its identity protects the publication transaction.
/// Recovery can read its due time even when deserializing the application tevent will fail. Each publication
/// try reads a fresh copy of the scheduled payload, with the original tevent's identity.</summary>
sealed class ScheduledTeventPublication(string teventTypeId, string serializedTevent, DateTime earliestHandlingTimeUtc) : Remotable.ExactlyOnce.Tommand
{
   public string TeventTypeId { get; } = teventTypeId;
   public string SerializedTevent { get; } = serializedTevent;
   public DateTime EarliestHandlingTimeUtc { get; } = earliestHandlingTimeUtc;

   internal static ScheduledTeventPublication Of(IExactlyOnceTevent tevent, DateTime earliest, IUnitOfWorkResolver scope) =>
      new(scope.Resolve<ITypeMap>().GetId(tevent.GetType()).CanonicalString, scope.Resolve<ITessagingSerializer>().SerializeTessage(tevent), earliest);

   internal Task PublishWithinAsync(IUnitOfWorkResolver scope, CancellationToken cancellationToken)
   {
      var type = scope.Resolve<ITypeMap>().GetId(TeventTypeId).Type;
      var tevent = (IExactlyOnceTevent)scope.Resolve<ITessagingSerializer>().DeserializeTessage(type, SerializedTevent);
      return scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent, cancellationToken);
   }
}
