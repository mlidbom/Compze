using System.Globalization;
using System.Text;
using Compze.Threading.Exceptions;
using Compze.Tessaging._internal.TessagesInFlight;

namespace Compze.Tessaging._private.TessagesInFlight;

class AwaitNoTessagesInFlightTimeoutException(AwaitingConditionTimeoutException innerException, IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight, IReadOnlyDictionary<string, int> pendingObservations, int backlogsBeingLoaded)
   : Exception(FormatMessage(tessagesInFlight, pendingObservations, backlogsBeingLoaded), innerException)
{
   static string FormatMessage(IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight, IReadOnlyDictionary<string, int> pendingObservations, int backlogsBeingLoaded)
   {
      var sb = new StringBuilder();
      sb.AppendLine("AwaitNoTessagesInFlightAsync timed out.");
      if(backlogsBeingLoaded != 0) sb.AppendLine(CultureInfo.InvariantCulture, $"Exactly-once backlogs still being loaded: {backlogsBeingLoaded}");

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
         if(tessage.ReceiversItIsBeingDeliveredTo.Count > 0)
            sb.AppendLine(CultureInfo.InvariantCulture, $"Still held by its sender's exactly-once delivery stream to: {string.Join(", ", tessage.ReceiversItIsBeingDeliveredTo)}");
         if(tessage.EndpointsThatAreToHandleIt.Count > 0)
            sb.AppendLine(CultureInfo.InvariantCulture, $"To be handled by: {string.Join(", ", tessage.EndpointsThatAreToHandleIt)}");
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
