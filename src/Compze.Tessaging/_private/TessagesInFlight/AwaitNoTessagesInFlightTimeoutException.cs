using System.Globalization;
using System.Text;
using Compze.Tessaging.Endpoints;
using Compze.Threading.Exceptions;
using Compze.Tessaging._internal.TessagesInFlight;

namespace Compze.Tessaging._private.TessagesInFlight;

///<summary>The testing host's wait for no tessages in flight timed out (<see cref="ITessagesInFlightTracker.AwaitNoTessagesInFlightAsync"/>).<br/>
/// It tells, for each tessage still in flight, who holds it, since when, and what the holder is doing, where the holder tells<br/>
/// (<see cref="TessageHolderStep"/>); which tevent observations are still pending; and to which peers connections are still being<br/>
/// installed.</summary>
class AwaitNoTessagesInFlightTimeoutException(AwaitingConditionTimeoutException innerException, IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight, IReadOnlyDictionary<string, int> pendingObservations, int backlogsBeingLoaded, int outboxNumberingsDue,
                                               IReadOnlyList<EndpointId> peersOfTheConnectionsBeingInstalled)
   : Exception(FormatMessage(tessagesInFlight, pendingObservations, backlogsBeingLoaded, outboxNumberingsDue, peersOfTheConnectionsBeingInstalled), innerException)
{
   static string FormatMessage(IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight, IReadOnlyDictionary<string, int> pendingObservations, int backlogsBeingLoaded, int outboxNumberingsDue,
                               IReadOnlyList<EndpointId> peersOfTheConnectionsBeingInstalled)
   {
      var sb = new StringBuilder();
      sb.AppendLine("AwaitNoTessagesInFlightAsync timed out.");
      if(backlogsBeingLoaded != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Exactly-once backlogs still being loaded: {backlogsBeingLoaded}");
      if(outboxNumberingsDue != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Rounds of an outbox's numbering still due: {outboxNumberingsDue}");
      if(peersOfTheConnectionsBeingInstalled.Count != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Connections still being installed, to the peers: {string.Join(", ", peersOfTheConnectionsBeingInstalled)}");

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
         foreach(var (receiverId, holding) in tessage.ReceiversItIsBeingDeliveredTo)
            sb.AppendLine(CultureInfo.InvariantCulture, $"Held by its sender's {tier} delivery stream to {receiverId}, {holding.DescribedFor(tessage.TessageId)}");
         foreach(var (endpointId, holding) in tessage.EndpointsThatAreToHandleIt)
            sb.AppendLine(CultureInfo.InvariantCulture, $"To be handled by {endpointId}, {holding.DescribedFor(tessage.TessageId)}");
         sb.AppendLine(CultureInfo.InvariantCulture,
                       $"""
                        Body:
                        {tessage.Body}
                        """);
         foreach(var (endpointId, exception) in tessage.LastFailedTries)
            sb.AppendLine(CultureInfo.InvariantCulture,
                          $"""
                           Being tried again in {endpointId}, after a try that failed with:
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
