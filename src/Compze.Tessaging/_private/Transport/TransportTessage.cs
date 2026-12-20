using System.Diagnostics.CodeAnalysis;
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
      readonly TessagingSerializer _serializer;
      internal readonly string Body;
      internal readonly TypeId TessageTypeId;
      readonly Type _tessageType;
      readonly ITypeMap _typeMap;
      IExactlyOnceTevent? _wrappedTevent;
      internal readonly TransportTessageType TessageTypeEnum;

      ///<summary>The tessage's coordinates in its pair's delivery stream — what inbox admission is decided on. Carried by every<br/>
      /// exactly-once tessage arriving over the wire; null on the tiers that have no delivery stream, and on a tessage the<br/>
      /// inbox recovery scan reloads from its own rows, which was admitted before the crash and faces no admission check again.</summary>
      internal readonly DeliveryStreamPosition? DeliveryStreamPosition;

      ITessage? _tessage;

      ///<summary>The validated application tessage, unwrapped for an exactly-once tevent, if it has been deserialized (<see cref="DeserializeTessageAndCacheForNextCall"/>): null until then,<br/>
      /// and for good when its body can't be deserialized.</summary>
      internal ITessage? DeserializedApplicationTessage => _wrappedTevent ?? _tessage;

      ///<summary>The actual type inside a publisher wrapper when handling read it successfully. Without one the inbox can<br/>
      /// still use the type the wrapper declares, even when the body itself could not be read.</summary>
      internal TypeId? WrappedTeventTypeId => _wrappedTevent is {} tevent && _typeMap.TryGetId(tevent.GetType(), out var id) ? id : null;

      internal ITessage DeserializeTessageAndCacheForNextCall()
      {
         if(_tessage == null)
         {
            var deserialized = Deserialized();
            if(deserialized is IPublisherTevent<IExactlyOnceTevent> wrapper) _wrappedTevent = wrapper.Tevent;
            _tessage = deserialized;
         }

         return _tessage;
      }

      ///<summary>Deserializes the tessage and keeps it, for its handlers (<see cref="DeserializeTessageAndCacheForNextCall"/>): what<br/>
      /// that fails with, or null if it didn't.</summary>
      internal Exception? TheFailureToDeserializeAndKeepIt() => TheFailureToRead(() => DeserializeTessageAndCacheForNextCall());

      ///<summary>Reads the application tessage, unwrapped for an exactly-once tevent, from the body without keeping it, unless it was<br/>
      /// kept already: for one question about it, such as the inbox's ordering partitioner's, about a tessage that may wait long<br/>
      /// before it is handled. False when the body can't be read.</summary>
      internal bool TryReadApplicationTessageWithoutKeepingIt([NotNullWhen(true)] out ITessage? applicationTessage)
      {
         var read = DeserializedApplicationTessage;
         if(read == null && TheFailureToRead(() => read = ApplicationTessageOf(Deserialized())) != null) read = null;
         applicationTessage = read;
         return read != null;
      }

      static ITessage ApplicationTessageOf(ITessage deserialized) => deserialized is IPublisherTevent<IExactlyOnceTevent> wrapper ? wrapper.Tevent : deserialized;

      ///<summary>What reading the tessage from its body with <paramref name="read"/> fails with, or null if it didn't: a body this<br/>
      /// endpoint can't read, as after a deployment that changed the tessage's class, which no try of its handling can mend.</summary>
      static Exception? TheFailureToRead(Action read)
      {
         try
         {
            read();
            return null;
         }
#pragma warning disable CA1031 //Whatever deserializing the body fails with, the inbox marks the tessage failed with it: see HandlerExecutionTask.MarkFailedOnFirstHandlingAttemptAsync.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            return failure;
         }
      }

      ITessage Deserialized()
      {
         var deserialized = TessageTypeEnum is TransportTessageType.ExactlyOnceTevent or TransportTessageType.BestEffortTevent
                               ? _serializer.DeserializeReceivedTevent(_tessageType, Body)
                               : _serializer.DeserializeTessage(_tessageType, Body);

         if(deserialized is IPublisherTevent<IExactlyOnceTevent> wrapper) State.Assert(TessageId == wrapper.Tevent.Id);
         else if(deserialized is ITessageWithIdentity identified) State.Assert(TessageId == identified.Id);
         return deserialized;
      }

      internal InComing(string body, string persistedTypeString, TessageId tessageId, ITypeMap typeMap, TessagingSerializer serializer, DeliveryStreamPosition? deliveryStreamPosition = null)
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

   ///<summary>A tessage as the wire carries it: its id, its type and its serialized body.</summary>
   public class OutGoing
   {
      internal readonly TessageId TessageId;

      internal readonly TypeId Type;
      internal readonly string Body;
      internal readonly TransportTessageType TessageTypeEnum;

      ///<summary>The tessage's sequence number in the sender-receiver pair's delivery stream, assigned by the outbox's numbering<br/>
      /// once the unit of work that saved it has committed (see <see cref="DeliveryStreamPosition"/>): the exactly-once send queue's ordering key, and what the wire envelope<br/>
      /// carries to the receiver's inbox. Null on the best-effort tier, which has no delivery stream sequence.</summary>
      internal readonly long? DeliveryStreamSequenceNumber;

      internal static OutGoing Create(ITessage tessage, TessageId dedupId, ITypeMap typeMap, TessagingSerializer serializer)
      {
         var body = serializer.SerializeTessage(tessage);
         return new OutGoing(typeMap.GetId(tessage.GetType()), body, dedupId);
      }

      internal OutGoing(TypeId typeId, string body, TessageId tessageId, long? deliveryStreamSequenceNumber = null)
      {
         Type = typeId;
         TessageId = tessageId;
         Body = body;
         TessageTypeEnum = typeId.Type.TransportTessageType();
         DeliveryStreamSequenceNumber = deliveryStreamSequenceNumber;
      }
   }
}
