using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Transport;

///<summary>Which kind of conversation a <see cref="TransportRequest"/> opens — carried by the framed-connection transports, named pipes and TCP, as the request's kind field.<br/>
/// The receiving server dispatches to the handler registered for the kind.</summary>
enum TransportRequestKind
{
   ///<summary>An exactly-once tevent for the receiving endpoint's inbox. The response is an empty-payload acknowledgement written after the inbox has registered the tevent.</summary>
   ExactlyOnceTevent = 1,
   ///<summary>A tommand for the durable inbox stream. The receiver acknowledges exactly-once admission at this
   /// wire position. Its registered method follows the transactional or nontransactional contract declared by the tommand type.</summary>
   ExactlyOnceTommand = 2,
   ///<summary>A typermedia tuery. The response payload is the serialized tuery result.</summary>
   TypermediaTuery = 3,
   ///<summary>A typermedia tommand that returns a result. The response payload is the serialized result.</summary>
   TypermediaTommandWithResult = 4,
   ///<summary>A typermedia tommand with no result. The response is an empty-payload acknowledgement.</summary>
   TypermediaVoidTommand = 5,
   ///<summary>An endpoint-discovery query (see <see cref="EndpointInformationQueryExecutor"/>). The response payload is the serialized query result.</summary>
   EndpointDiscoveryQuery = 6,
   ///<summary>A best-effort tevent — a remotable tevent whose type declares no exactly-once guarantee — dispatched directly to the receiving<br/>
   /// endpoint's handlers: no inbox, no dedup, no retry. The response is an empty-payload acknowledgement written after the handlers have<br/>
   /// executed, so one-tessage-in-flight-per-destination keeps handling in send order.</summary>
   BestEffortTevent = 7,
   ///<summary>A batch of exactly-once tessages of one sender's delivery stream, consecutive in it: each as an<br/>
   /// <see cref="ExactlyOnceTevent"/> or <see cref="ExactlyOnceTommand"/> request would carry it. The receiver admits them as one.<br/>
   /// The response is an empty-payload acknowledgement written after the inbox has registered them all.</summary>
   //wip: the prototype of src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md. Built for main, it
   //   replaces the two single kinds above, and the protocol's version goes up.
   ExactlyOnceTessages = 8
}
