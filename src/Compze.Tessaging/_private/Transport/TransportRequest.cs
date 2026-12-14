
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.Endpoints._private;
using Compze.TypeIdentifiers;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>One request sent to an endpoint's transport server (<see cref="IEndpointTransportServer"/>): the transport-level envelope<br/>
/// (<see cref="Kind"/>, <see cref="TessageId"/>, <see cref="PayloadTypeIdString"/>) plus the serialized tessage <see cref="Body"/>.<br/>
/// The framed-connection transports, named pipes and TCP, carry it as a framed message.</summary>
class TransportRequest
{
   ///<summary>Which kind of conversation this request opens; the server dispatches to the handler registered for it.</summary>
   internal TransportRequestKind Kind { get; }

   internal RemoteCallDeadline? Deadline { get; }

   internal static bool IsTypermedia(TransportRequestKind kind) =>
      kind is TransportRequestKind.TypermediaTuery or TransportRequestKind.TypermediaTommandWithResult or TransportRequestKind.TypermediaVoidTommand;

   ///<summary>The tessage's id. Kinds that carry no tessage of an id of its own, such as tueries and endpoint-discovery queries, send<br/>
   /// a fresh id, which the receiver ignores.</summary>
   internal TessageId TessageId { get; }

   ///<summary>The canonical string of the payload type's type id (<c>TypeId.CanonicalString</c>); the receiver resolves it to the .NET type to deserialize <see cref="Body"/> as.</summary>
   internal string PayloadTypeIdString { get; }

   ///<summary>The payload type's name, and the name and version of each assembly its parts are declared in, as the sender has<br/>
   /// them: what a receiver that doesn't map the type names it by.</summary>
   internal string PayloadTypeName { get; }

   ///<summary>The serialized tessage.</summary>
   internal string Body { get; }

   ///<summary>Which instance of which endpoint published the tevent, carried by a best-effort tevent so the subscriber can<br/>
   /// order a publisher's instances: it handles one instance's tevents at a time. Null for every other kind.</summary>
   internal EndpointInstance? Publisher { get; }

   ///<summary>The presence at this endpoint's transport server of the client instance that sent this request: null for a request<br/>
   /// this endpoint sends, or one it executes itself through its loopback.</summary>
   internal IClientInstancePresence? SenderPresence { get; }

   ///<summary>The tessages a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request carries, consecutive members of one<br/>
   /// sender's delivery stream, in its order. Null for every other kind.</summary>
   internal IReadOnlyList<ExactlyOnceTessage>? ExactlyOnceTessages { get; }

   ///<summary>A <see cref="TransportRequestKind.ExactlyOnceTessages"/> request carrying <paramref name="exactlyOnceTessages"/>. Its<br/>
   /// <see cref="TessageId"/> and type are its first tessage's, by which diagnostics name it.</summary>
   internal TransportRequest(IReadOnlyList<ExactlyOnceTessage> exactlyOnceTessages)
      : this(TransportRequestKind.ExactlyOnceTessages, FirstOf(exactlyOnceTessages).TessageId, FirstOf(exactlyOnceTessages).TypeIdString, FirstOf(exactlyOnceTessages).TypeName, body: "")
   {
      if(exactlyOnceTessages.Any(it => it.DeliveryStreamPosition.SenderEndpointId != exactlyOnceTessages[0].DeliveryStreamPosition.SenderEndpointId))
         throw new InvalidDataException($"{TransportRequestKind.ExactlyOnceTessages} carries the tessages of one sender's delivery stream.");
      ExactlyOnceTessages = exactlyOnceTessages;
   }

   ///<summary>A <see cref="TransportRequestKind.ExactlyOnceTessages"/> request as it was read from the wire, sent by the client<br/>
   /// instance whose presence is <paramref name="senderPresence"/>.</summary>
   internal TransportRequest(IReadOnlyList<ExactlyOnceTessage> exactlyOnceTessages, IClientInstancePresence senderPresence)
      : this(exactlyOnceTessages) => SenderPresence = senderPresence;

   static ExactlyOnceTessage FirstOf(IReadOnlyList<ExactlyOnceTessage> exactlyOnceTessages) =>
      exactlyOnceTessages.Count > 0 ? exactlyOnceTessages[0] : throw new InvalidDataException($"{TransportRequestKind.ExactlyOnceTessages} carries at least one tessage.");

   ///<summary>A request to send, of a payload of the type <paramref name="payloadType"/>.</summary>
   internal TransportRequest(TransportRequestKind kind, TessageId tessageId, TypeId payloadType, string body, RemoteCallDeadline? deadline = null, EndpointInstance? publisher = null)
      : this(kind, tessageId, payloadType.CanonicalString, NameOf(payloadType.Type), body, deadline, publisher) {}

   ///<summary>A request as it was read from the wire, sent by the client instance whose presence is <paramref name="senderPresence"/>.</summary>
   internal TransportRequest(TransportRequestKind kind, TessageId tessageId, string payloadTypeIdString, string payloadTypeName, string body, RemoteCallDeadline? deadline, EndpointInstance? publisher, IClientInstancePresence senderPresence)
      : this(kind, tessageId, payloadTypeIdString, payloadTypeName, body, deadline, publisher) => SenderPresence = senderPresence;

   ///<summary>A request of a payload whose type is named by <paramref name="payloadTypeIdString"/> and <paramref name="payloadTypeName"/>.</summary>
   internal TransportRequest(TransportRequestKind kind, TessageId tessageId, string payloadTypeIdString, string payloadTypeName, string body, RemoteCallDeadline? deadline = null, EndpointInstance? publisher = null)
   {
      if(IsTypermedia(kind) != deadline.HasValue) throw new InvalidDataException($"Invalid deadline for {kind}.");
      if((kind == TransportRequestKind.BestEffortTevent) != (publisher != null)) throw new InvalidDataException($"Invalid publisher for {kind}.");
      Publisher = publisher;
      Deadline = deadline;
      Kind = kind;
      TessageId = tessageId;
      PayloadTypeIdString = payloadTypeIdString;
      PayloadTypeName = payloadTypeName;
      Body = body;
   }

   internal static string NameOf(Type payloadType) =>
      $"{payloadType.GetFullNameCompilable()} ({string.Join(", ", AssembliesOf(payloadType).Distinct().Select(assembly => $"{assembly.GetName().Name} {assembly.GetName().Version}"))})";

   static IEnumerable<System.Reflection.Assembly> AssembliesOf(Type type) =>
      type.HasElementType
         ? AssembliesOf(type.GetElementType()!)
         : [type.Assembly, ..type.GenericTypeArguments.SelectMany(AssembliesOf)];

   ///<summary>An exactly-once tessage, as a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request carries it.</summary>
   internal sealed class ExactlyOnceTessage
   {
      internal TessageId TessageId { get; }

      ///<summary>The canonical string of the tessage type's type id (<c>TypeId.CanonicalString</c>).</summary>
      internal string TypeIdString { get; }

      ///<summary>The tessage type's name, as <see cref="TransportRequest.NameOf"/> gives it: what a receiver that doesn't map the type<br/>
      /// names it by.</summary>
      internal string TypeName { get; }

      ///<summary>The serialized tessage.</summary>
      internal string Body { get; }

      ///<summary>Where the tessage sits in its sender-receiver pair's delivery stream, and the predecessor it declares, by which<br/>
      /// the receiver's inbox admits it in stream order.</summary>
      internal DeliveryStreamPosition DeliveryStreamPosition { get; }

      internal ExactlyOnceTessage(TessageId tessageId, string typeIdString, string typeName, string body, DeliveryStreamPosition deliveryStreamPosition)
      {
         TessageId = tessageId;
         TypeIdString = typeIdString;
         TypeName = typeName;
         Body = body;
         DeliveryStreamPosition = deliveryStreamPosition;
      }
   }
}
