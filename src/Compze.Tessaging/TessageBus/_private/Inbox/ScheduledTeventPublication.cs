using Compze.DependencyInjection;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>A private obligation of the publisher's inbox. Its identity protects the publication transaction.
/// Recovery can read its due time even when deserializing the application tevent will fail. Each publication
/// try reads a fresh copy of the scheduled payload, with the original tevent's identity.</summary>
sealed class ScheduledTeventPublication(string teventTypeId, string serializedTevent, DateTime earliestHandlingTimeUtc) : Remotable.ExactlyOnce.Tommand
{
   public string TeventTypeId { get; } = teventTypeId;
   public string SerializedTevent { get; private set; } = serializedTevent;
   public DateTime EarliestHandlingTimeUtc { get; } = earliestHandlingTimeUtc;

   internal static ScheduledTeventPublication Of(IExactlyOnceTevent tevent, DateTime earliest, IUnitOfWorkResolver scope) =>
      new(scope.Resolve<ITypeMap>().GetId(tevent.GetType()).CanonicalString, scope.Resolve<TessagingSerializer>().SerializeTessage(tevent), earliest);

   ///<summary>Has the publication carry <paramref name="serializedTevent"/> as the tevent it publishes: as a migration of the inbox's serialized data<br/>
   /// rewrites the tevent of a publication it read, before it writes the publication again.</summary>
   internal void CarryTheTeventAs(string serializedTevent) => SerializedTevent = serializedTevent;

   internal Task PublishWithinAsync(IUnitOfWorkResolver scope, CancellationToken cancellationToken)
   {
      var type = scope.Resolve<ITypeMap>().GetId(TeventTypeId).Type;
      var tevent = (IExactlyOnceTevent)scope.Resolve<TessagingSerializer>().DeserializeTessage(type, SerializedTevent);
      return scope.Resolve<IUnitOfWorkTeventPublisher>().PublishAsync(tevent, cancellationToken);
   }
}
