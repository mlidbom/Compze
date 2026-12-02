using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._internal.Transport.AspNetCore;

#pragma warning disable CA1724 // Nested type names intentionally match namespace concepts
static class HttpConstants
{
   ///<summary>The version of the wire contract that this transport speaks. The framed-connection transports say the same<br/>
   /// number in their preface (<c>ExchangeFraming.Version</c>): a change to what a request or a response carries changes both.</summary>
   public const string ProtocolVersion = "3";
   public const string VersionedRoute = "compze/v" + ProtocolVersion;

   ///<summary>The route prefixes of the versions before this one that had a prefix. A request on one of them is answered<br/>
   /// with a refusal that names this version, as one on the routes of the first version, which had none.</summary>
   public const string VersionedRouteOfVersion2 = "compze/v2";

   internal static int StatusCode(TransportOutcome outcome) => outcome switch
   {
      TransportOutcome.Success => 200,
      TransportOutcome.StoppingBeforeExecution => 503,
      TransportOutcome.ExpiredBeforeExecution => 408,
      TransportOutcome.RefusedBeforeExecution => 409,
      TransportOutcome.HandlerFailed or TransportOutcome.OutcomeUnknown => 500,
      _ => throw new InvalidDataException($"Unsupported HTTP transport outcome {outcome}.")
   };

   public static class Routes
   {
      public static class Typermedia
      {
         public const string TommandNoResult = "internal/rpc/tommand-no-result";
         public const string Tuery = "internal/rpc/tuery";
         public const string TommandWithResult = "internal/rpc/tommand-with-result";
      }

      public static class EndpointInformation
      {
         public const string Query = "internal/endpoint-discovery/query";
      }

      public static class Tessaging
      {
         public const string Tevent = "internal/tessaging/tevent";
         public const string Tommand = "internal/tessaging/tommand";
         public const string BestEffortTevent = "internal/tessaging/best-effort-tevent";
      }
   }

   public static class Headers
   {
      ///<summary>How many milliseconds remained until a typermedia call's deadline when its caller sent it. The receiver<br/>
      /// counts them from when the call arrives, by its own clock.</summary>
      public const string DeadlineMillisecondsRemaining = "Compze-Deadline-Remaining-Ms";
      public const string Protocol = "Compze-Protocol";
      public const string Outcome = "Compze-Outcome";
      public const string TessageId = nameof(TessageId);
      public const string PayLoadTypeId = nameof(PayLoadTypeId);
      ///<summary>The payload type's name (<c>TransportRequest.PayloadTypeName</c>), escaped as a URI's data, since a type's name may hold characters a header can't.</summary>
      public const string PayloadTypeName = nameof(PayloadTypeName);
      public const string SenderEndpointId = nameof(SenderEndpointId);
      public const string DeliveryStreamSequenceNumber = nameof(DeliveryStreamSequenceNumber);
      public const string DeliveryStreamPredecessorSequenceNumber = nameof(DeliveryStreamPredecessorSequenceNumber);
   }
}
