
using Compze.Internals.SystemCE.ReflectionCE;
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

   ///<summary>The envelope identity infrastructure dedups on, when the kind participates in deduplication (the exactly-once kinds).<br/>
   /// Kinds that carry no dedup identity (tueries, endpoint-discovery queries) send a fresh id, which the receiver ignores.</summary>
   internal TessageId TessageId { get; }

   ///<summary>The canonical string of the payload type's type id (<c>TypeId.CanonicalString</c>); the receiver resolves it to the .NET type to deserialize <see cref="Body"/> as.</summary>
   internal string PayloadTypeIdString { get; }

   ///<summary>The payload type's name, and the name and version of each assembly its parts are declared in, as the sender has<br/>
   /// them: what a receiver that doesn't map the type names it by.</summary>
   internal string PayloadTypeName { get; }

   ///<summary>The serialized tessage.</summary>
   internal string Body { get; }

   ///<summary>The tessage's coordinates in its sender-receiver pair's delivery stream — sender endpoint and dense sequence<br/>
   /// number — carried by the exactly-once kinds so the receiver's inbox can admit in stream order. Null for every<br/>
   /// other kind, which rides no delivery stream.</summary>
   internal DeliveryStreamPosition? DeliveryStreamPosition { get; }

   ///<summary>Which instance of which endpoint published the tevent, carried by a best-effort tevent so the subscriber can<br/>
   /// order a publisher's instances: it handles one instance's tevents at a time. Null for every other kind.</summary>
   internal EndpointInstance? Publisher { get; }

   ///<summary>The presence at this endpoint's transport server of the client instance that sent this request: null for a request<br/>
   /// this endpoint sends, or one it executes itself through its loopback.</summary>
   internal IClientInstancePresence? SenderPresence { get; }

   ///<summary>The tessages a <see cref="TransportRequestKind.ExactlyOnceTessages"/> request carries, in their delivery stream's<br/>
   /// order, each as a request of its own kind would carry it. Null for every other kind.</summary>
   internal IReadOnlyList<TransportRequest>? ExactlyOnceTessages { get; }

   ///<summary>A request of the kind <see cref="TransportRequestKind.ExactlyOnceTessages"/>, carrying <paramref name="exactlyOnceTessages"/>.<br/>
   /// Diagnostics name it by its first.</summary>
   internal TransportRequest(IReadOnlyList<TransportRequest> exactlyOnceTessages)
      : this(TransportRequestKind.ExactlyOnceTessages, FirstOf(exactlyOnceTessages).TessageId, FirstOf(exactlyOnceTessages).PayloadTypeIdString, FirstOf(exactlyOnceTessages).PayloadTypeName, body: "")
   {
      if(exactlyOnceTessages.Any(it => it.Kind is not (TransportRequestKind.ExactlyOnceTevent or TransportRequestKind.ExactlyOnceTommand) || it.DeliveryStreamPosition == null))
         throw new InvalidDataException($"{TransportRequestKind.ExactlyOnceTessages} carries only exactly-once tessages, each with its delivery stream position.");
      ExactlyOnceTessages = exactlyOnceTessages;
   }

   ///<summary>A <see cref="TransportRequestKind.ExactlyOnceTessages"/> request as it was read from the wire, sent by the client<br/>
   /// instance whose presence is <paramref name="senderPresence"/>.</summary>
   internal TransportRequest(IReadOnlyList<TransportRequest> exactlyOnceTessages, IClientInstancePresence senderPresence)
      : this(exactlyOnceTessages) => SenderPresence = senderPresence;

   static TransportRequest FirstOf(IReadOnlyList<TransportRequest> exactlyOnceTessages) =>
      exactlyOnceTessages.Count > 0 ? exactlyOnceTessages[0] : throw new InvalidDataException($"{TransportRequestKind.ExactlyOnceTessages} carries at least one tessage.");

   ///<summary>A request to send, of a payload of the type <paramref name="payloadType"/>.</summary>
   internal TransportRequest(TransportRequestKind kind, TessageId tessageId, TypeId payloadType, string body, DeliveryStreamPosition? deliveryStreamPosition = null, RemoteCallDeadline? deadline = null, EndpointInstance? publisher = null)
      : this(kind, tessageId, payloadType.CanonicalString, NameOf(payloadType.Type), body, deliveryStreamPosition, deadline, publisher) {}

   ///<summary>A request as it was read from the wire, sent by the client instance whose presence is <paramref name="senderPresence"/>.</summary>
   internal TransportRequest(TransportRequestKind kind, TessageId tessageId, string payloadTypeIdString, string payloadTypeName, string body, DeliveryStreamPosition? deliveryStreamPosition, RemoteCallDeadline? deadline, EndpointInstance? publisher, IClientInstancePresence senderPresence)
      : this(kind, tessageId, payloadTypeIdString, payloadTypeName, body, deliveryStreamPosition, deadline, publisher) => SenderPresence = senderPresence;

   ///<summary>A request of a payload whose type is named by <paramref name="payloadTypeIdString"/> and <paramref name="payloadTypeName"/>.</summary>
   internal TransportRequest(TransportRequestKind kind, TessageId tessageId, string payloadTypeIdString, string payloadTypeName, string body, DeliveryStreamPosition? deliveryStreamPosition = null, RemoteCallDeadline? deadline = null, EndpointInstance? publisher = null)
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
      DeliveryStreamPosition = deliveryStreamPosition;
   }

   internal static string NameOf(Type payloadType) =>
      $"{payloadType.GetFullNameCompilable()} ({string.Join(", ", AssembliesOf(payloadType).Distinct().Select(assembly => $"{assembly.GetName().Name} {assembly.GetName().Version}"))})";

   static IEnumerable<System.Reflection.Assembly> AssembliesOf(Type type) =>
      type.HasElementType
         ? AssembliesOf(type.GetElementType()!)
         : [type.Assembly, ..type.GenericTypeArguments.SelectMany(AssembliesOf)];
}
