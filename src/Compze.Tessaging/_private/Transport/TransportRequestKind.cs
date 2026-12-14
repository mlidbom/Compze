using Compze.Tessaging._private.Transport.Advertisement;

namespace Compze.Tessaging._private.Transport;

///<summary>Which kind of conversation a <see cref="TransportRequest"/> opens — carried by the framed-connection transports, named pipes and TCP, as the request's kind field.<br/>
/// The receiving server dispatches to the handler registered for the kind.</summary>
enum TransportRequestKind
{
   ///<summary>Exactly-once tessages for the receiving endpoint's inbox, tevents and tommands alike: one or more consecutive members of one<br/>
   /// sender's delivery stream (<see cref="TransportRequest.ExactlyOnceTessages"/>), which the inbox admits as one. The response is an<br/>
   /// empty-payload acknowledgement written after the inbox has registered them all.</summary>
   ExactlyOnceTessages = 1,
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
   BestEffortTevent = 7
}
