using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._internal.Transport.AspNetCore;

#pragma warning disable CA1724 // Nested type names intentionally match namespace concepts
static class HttpConstants
{
   public const string VersionedRoute = "compze/v2";
   public const string ProtocolVersion = "2";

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
      public const string Deadline = "Compze-Deadline-Unix-Ms";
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
