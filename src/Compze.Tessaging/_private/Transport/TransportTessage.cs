using Compze.Contracts;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._private.Transport;

static class TransportTessage
{
   public class InComing
   {
      internal readonly TessageId TessageId;
      readonly ITessagingSerializer _serializer;
      internal readonly string Body;
      internal readonly TypeId TessageTypeId;
      readonly Type _tessageType;
      readonly ITypeMap _typeMap;
      Type? _wrappedTeventType;
      internal readonly TransportTessageType TessageTypeEnum;

      ///<summary>The tessage's coordinates in its pair's delivery stream — what inbox admission is decided on. Carried by every<br/>
      /// exactly-once tessage arriving over the wire; null on the tiers that have no delivery stream, and on a tessage the<br/>
      /// inbox recovery scan reloads from its own rows, which was admitted before the crash and faces no admission check again.</summary>
      internal readonly DeliveryStreamPosition? DeliveryStreamPosition;

      ITessage? _tessage;

      ///<summary>The tessage, if it has been deserialized (<see cref="DeserializeTessageAndCacheForNextCall"/>): null until then,<br/>
      /// and for good when its body can't be deserialized.</summary>
      internal ITessage? DeserializedTessage => _tessage;

      ///<summary>The actual type inside a publisher wrapper when handling read it successfully. Without one the inbox can<br/>
      /// still use the type the wrapper declares, even when the body itself could not be read.</summary>
      internal TypeId? WrappedTeventTypeId => _wrappedTeventType is {} type && _typeMap.TryGetId(type, out var id) ? id : null;

      internal ITessage DeserializeTessageAndCacheForNextCall()
      {
         if(_tessage == null)
         {
            var deserialized = _serializer.DeserializeTessage(_tessageType, Body);

            State.Assert(deserialized switch
                         {
                            IPublisherTevent<IExactlyOnceTevent> wrapper => HasExpectedTeventId(wrapper.Tevent),
                            IAtMostOnceTessage atMostOnce => TessageId == atMostOnce.Id,
                            _ => true
                         });
            _tessage = deserialized;
         }

         return _tessage;
      }

      bool HasExpectedTeventId(IExactlyOnceTevent tevent)
      {
         _wrappedTeventType = tevent.GetType();
         return TessageId == tevent.Id;
      }

      internal InComing(string body, string persistedTypeString, TessageId tessageId, ITypeMap typeMap, ITessagingSerializer serializer, DeliveryStreamPosition? deliveryStreamPosition = null)
      {
         _serializer = serializer;
         _typeMap = typeMap;
         Body = body;
         TessageTypeId = typeMap.GetId(persistedTypeString);
         _tessageType = TessageTypeId.Type;
         TessageTypeEnum = _tessageType.TransportTessageType();
         TessageId = tessageId;
         DeliveryStreamPosition = deliveryStreamPosition;
      }
   }

   public class OutGoing
   {
      internal ITessage Tessage { get; }
      internal readonly TessageId TessageId;

      internal readonly TypeId Type;
      internal readonly string Body;
      internal readonly TransportTessageType TessageTypeEnum;

      ///<summary>The tessage's sequence number in the sender-receiver pair's delivery stream, assigned by the outbox save<br/>
      /// (see <see cref="DeliveryStreamPosition"/>): the exactly-once send queue's ordering key, and what the wire envelope<br/>
      /// carries to the receiver's inbox. Null on the best-effort tier, which has no delivery stream sequence.</summary>
      internal readonly long? DeliveryStreamSequenceNumber;

      internal static OutGoing Create(ITessage tessage, TessageId dedupId, ITypeMap typeMap, ITessagingSerializer serializer)
      {
         var body = serializer.SerializeTessage(tessage);
         var type = typeMap.GetId(tessage.GetType());
         TransportText.ValidateRequest(body, type.CanonicalString, TransportRequest.NameOf(type.Type));
         return new OutGoing(type, body, tessage, dedupId);
      }

      internal OutGoing AtSequence(long sequence) => new(Type, Body, Tessage, TessageId, sequence);

      internal OutGoing(TypeId typeId, string body, ITessage tessage, TessageId tessageId, long? deliveryStreamSequenceNumber = null)
      {
         Tessage = tessage;
         Type = typeId;
         TessageId = tessageId;
         Body = body;
         TessageTypeEnum = typeId.Type.TransportTessageType();
         DeliveryStreamSequenceNumber = deliveryStreamSequenceNumber;
      }
   }
}
