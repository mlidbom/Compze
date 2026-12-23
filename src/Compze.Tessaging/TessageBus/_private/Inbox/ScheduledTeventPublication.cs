using Compze.DependencyInjection;
using Compze.Tessaging._internal.SqlLayer.StoredTessageTypes;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>A private obligation of the publisher's inbox. Its identity protects the publication transaction.
/// Recovery can read its due time even when deserializing the application tevent will fail. Each publication
/// attempt reads a fresh copy of the scheduled payload, with the original tevent's identity.</summary>
sealed class ScheduledTeventPublication(string teventTypeId, string serializedTevent, DateTime earliestHandlingTimeUtc) : Remotable.ExactlyOnce.Tommand
{
   public string TeventTypeId { get; } = teventTypeId;
   public string SerializedTevent { get; private set; } = serializedTevent;
   public DateTime EarliestHandlingTimeUtc { get; } = earliestHandlingTimeUtc;

   internal static ScheduledTeventPublication Create(IExactlyOnceTevent tevent, DateTime earliest, IUnitOfWorkResolver scope)
   {
      var type = scope.Resolve<ITypeMap>().GetId(tevent.GetType());
      scope.Resolve<StoredTypes>().StoreName(type);
      return new ScheduledTeventPublication(type.CanonicalString, scope.Resolve<TessagingSerializer>().SerializeTessage(tevent), earliest);
   }

   ///<summary>Updates the serialized tevent during an inbox data migration.</summary>
   internal void SetSerializedTevent(string serializedTevent) => SerializedTevent = serializedTevent;

   ///<summary>Whether the tevent's type is gone from the endpoint's code, whose types <paramref name="typeMap"/> has, so that it can't be published.</summary>
   internal bool IsTeventTypeGone(ITypeMap typeMap) => !typeMap.TryGetId(TeventTypeId, out _);

   internal Task PublishAsync(IUnitOfWorkResolver scope, CancellationToken cancellationToken)
   {
      var type = scope.Resolve<ITypeMap>().GetId(TeventTypeId).Type;
      var tevent = (IExactlyOnceTevent)scope.Resolve<TessagingSerializer>().DeserializeTessage(type, SerializedTevent);
      return scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent, cancellationToken);
   }
}
