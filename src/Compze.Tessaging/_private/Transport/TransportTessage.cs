using System.Diagnostics.CodeAnalysis;
using Compze.Internals.Contracts;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.Transport;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging._private.Transport;

static class TransportTessage
{
   public class Incoming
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

      ///<summary>The validated application tessage, unwrapped for an exactly-once tevent, if it has been deserialized (<see cref="GetOrDeserializeTessage"/>): null until then,<br/>
      /// and for good when its body can't be deserialized.</summary>
      internal ITessage? DeserializedApplicationTessage => _wrappedTevent ?? _tessage;

      ///<summary>The actual type inside a publisher wrapper when handling read it successfully. Without one the inbox can<br/>
      /// still use the type the wrapper declares, even when the body itself could not be read.</summary>
      internal TypeId? WrappedTeventTypeId => _wrappedTevent is {} tevent && _typeMap.TryGetId(tevent.GetType(), out var id) ? id : null;

      internal ITessage GetOrDeserializeTessage()
      {
         if(_tessage == null)
         {
            var deserialized = DeserializeTessage();
            if(deserialized is IPublisherTevent<IExactlyOnceTevent> wrapper) _wrappedTevent = wrapper.Tevent;
            _tessage = deserialized;
         }

         return _tessage;
      }

      ///<summary>Returns the failure from <see cref="GetOrDeserializeTessage"/> or null if the tessage is cached successfully.</summary>
      internal Exception? DeserializeAndCacheOrReturnFailure() => ReadOrReturnFailure(() => GetOrDeserializeTessage());

      ///<summary>Returns the application tessage, unwrapping exactly-once tevents. Reuses an existing cached value<br/>
      /// without caching a new one. The ordering partitioner can inspect a tessage long before handling starts.<br/>
      /// Returns false if deserialization fails.</summary>
      internal bool TryReadApplicationTessageWithoutCaching([NotNullWhen(true)] out ITessage? applicationTessage)
      {
         var read = DeserializedApplicationTessage;
         if(read == null && ReadOrReturnFailure(() => read = GetApplicationTessage(DeserializeTessage())) != null) read = null;
         applicationTessage = read;
         return read != null;
      }

      static ITessage GetApplicationTessage(ITessage deserialized) => deserialized is IPublisherTevent<IExactlyOnceTevent> wrapper ? wrapper.Tevent : deserialized;

      ///<summary>Returns a deserialization failure or null on success. A handling retry cannot fix an unreadable body.</summary>
      static Exception? ReadOrReturnFailure(Action read)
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

      ITessage DeserializeTessage()
      {
         var deserialized = TessageTypeEnum is TransportTessageType.ExactlyOnceTevent or TransportTessageType.BestEffortTevent
                               ? _serializer.DeserializeReceivedTevent(_tessageType, Body)
                               : _serializer.DeserializeTessage(_tessageType, Body);

         if(deserialized is IPublisherTevent<IExactlyOnceTevent> wrapper) State.Assert(TessageId == wrapper.Tevent.Id);
         else if(deserialized is ITessageWithIdentity identified) State.Assert(TessageId == identified.Id);
         return deserialized;
      }

      internal Incoming(string body, string persistedTypeString, TessageId tessageId, ITypeMap typeMap, TessagingSerializer serializer, DeliveryStreamPosition? deliveryStreamPosition = null)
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
   public class Outgoing
   {
      internal readonly TessageId TessageId;

      internal readonly TypeId Type;
      internal readonly string Body;
      internal readonly TransportTessageType TessageTypeEnum;

      ///<summary>The tessage's sequence number in the sender-receiver pair's delivery stream, assigned by the outbox's numbering<br/>
      /// once the unit of work that saved it has committed (see <see cref="DeliveryStreamPosition"/>): the exactly-once send queue's ordering key, and what the wire envelope<br/>
      /// carries to the receiver's inbox. Null on the best-effort tier, which has no delivery stream sequence.</summary>
      internal readonly long? DeliveryStreamSequenceNumber;

      internal static Outgoing Create(ITessage tessage, TessageId dedupId, ITypeMap typeMap, TessagingSerializer serializer)
      {
         var body = serializer.SerializeTessage(tessage);
         return new Outgoing(typeMap.GetId(tessage.GetType()), body, dedupId);
      }

      internal Outgoing(TypeId typeId, string body, TessageId tessageId, long? deliveryStreamSequenceNumber = null)
      {
         Type = typeId;
         TessageId = tessageId;
         Body = body;
         TessageTypeEnum = typeId.Type.TransportTessageType();
         DeliveryStreamSequenceNumber = deliveryStreamSequenceNumber;
      }
   }
}
