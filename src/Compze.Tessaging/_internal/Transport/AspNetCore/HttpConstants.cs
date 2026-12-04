using System.Globalization;
using Compze.Tessaging._internal.Transport;

namespace Compze.Tessaging._internal.Transport.AspNetCore;

#pragma warning disable CA1724 // Nested type names intentionally match namespace concepts
static class HttpConstants
{
   ///<summary>The version of the wire contract that this transport speaks. The framed-connection transports say the same<br/>
   /// number in their preface (<c>ExchangeFraming.Version</c>): incompatible changes increment both. Optional extensions that older peers can ignore retain the version.</summary>
   public const string ProtocolVersion = "3";
   public static readonly int ProtocolVersionNumber = int.Parse(ProtocolVersion, CultureInfo.InvariantCulture);

   ///<summary>What the route of every request of this version begins with.</summary>
   public const string VersionedRoute = WhatTheRoutesOfEveryVersionBeginWith + ProtocolVersion;

   ///<summary>What the route of every request begins with, before the number of its version: every version but the first,<br/>
   /// whose routes had no such beginning. An endpoint answers a request on a route of a version it does not speak with a<br/>
   /// refusal that names its own version.</summary>
   public const string WhatTheRoutesOfEveryVersionBeginWith = "compze/v";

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
