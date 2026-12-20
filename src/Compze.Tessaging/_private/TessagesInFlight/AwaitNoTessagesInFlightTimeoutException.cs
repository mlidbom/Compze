using System.Globalization;
using System.Text;
using Compze.Tessaging.Endpoints;
using Compze.Threading.Exceptions;
using Compze.Tessaging._internal.TessagesInFlight;

namespace Compze.Tessaging._private.TessagesInFlight;

///<summary>The wait for no tessages in flight timed out. Reports holders and their current steps<br/>
/// (<see cref="TessageHolderStep"/>), pending observations, connections, backlog loads and outbox numbering rounds.</summary>
class AwaitNoTessagesInFlightTimeoutException(AwaitingConditionTimeoutException innerException, IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight, IReadOnlyDictionary<string, int> pendingObservations, int backlogsBeingLoaded, int outboxNumberingsDue,
                                               IReadOnlyList<EndpointId> pendingConnectionPeerIds)
   : Exception(FormatMessage(tessagesInFlight, pendingObservations, backlogsBeingLoaded, outboxNumberingsDue, pendingConnectionPeerIds), innerException)
{
   static string FormatMessage(IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight, IReadOnlyDictionary<string, int> pendingObservations, int backlogsBeingLoaded, int outboxNumberingsDue,
                               IReadOnlyList<EndpointId> pendingConnectionPeerIds)
   {
      var sb = new StringBuilder();
      sb.AppendLine("AwaitNoTessagesInFlightAsync timed out.");
      if(backlogsBeingLoaded != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Exactly-once backlogs still being loaded: {backlogsBeingLoaded}");
      if(outboxNumberingsDue != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Rounds of an outbox's numbering still due: {outboxNumberingsDue}");
      if(pendingConnectionPeerIds.Count != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Connections still being installed, to the peers: {string.Join(", ", pendingConnectionPeerIds)}");

      sb.Append(CultureInfo.InvariantCulture,
                $"""

                 ========== TESSAGES IN FLIGHT ({tessagesInFlight.Count}) ==========
                 """);

      foreach(var tessage in tessagesInFlight)
      {
         sb.AppendLine(CultureInfo.InvariantCulture,
                       $"""

                        --- TessageId: {tessage.TessageId} ---
                        Type: {tessage.TypeName}
                        """);
         var tier = tessage.IsBestEffort ? "best-effort" : "exactly-once";
         foreach(var (receiverId, holding) in tessage.PendingDeliveries)
            sb.AppendLine(CultureInfo.InvariantCulture, $"Held by its sender's {tier} delivery stream to {receiverId}, {holding.Describe(tessage.TessageId)}");
         foreach(var (endpointId, holding) in tessage.PendingHandlers)
            sb.AppendLine(CultureInfo.InvariantCulture, $"To be handled by {endpointId}, {holding.Describe(tessage.TessageId)}");
         sb.AppendLine(CultureInfo.InvariantCulture,
                       $"""
                        Body:
                        {tessage.Body}
                        """);
         foreach(var (endpointId, exception) in tessage.LastHandlingAttemptFailures)
            sb.AppendLine(CultureInfo.InvariantCulture,
                          $"""
                           Being retried in {endpointId} after a handling attempt failed with:
                           {exception}
                           """);
      }

      if(pendingObservations.Count > 0)
      {
         sb.AppendLine(CultureInfo.InvariantCulture,
                       $"""

                        ========== PENDING TEVENT OBSERVATIONS ({pendingObservations.Values.Sum()}) ==========
                        """);
         foreach(var pendingObservation in pendingObservations)
         {
            sb.AppendLine(CultureInfo.InvariantCulture, $"{pendingObservation.Key}: {pendingObservation.Value} queued but not yet dispatched");
         }
      }

      return sb.ToString();
   }
}
