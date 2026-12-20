using System.Globalization;
using System.Text;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Threading;
using Compze.Threading.Exceptions;
using Compze.Tessaging._internal.TessagesInFlight;

namespace Compze.Tessaging._private.TessagesInFlight;

///<summary>The wait for a handling failure timed out. Reports unobserved failures and pending retries.</summary>
class AwaitHandlingFailureTimeoutException(AwaitingConditionTimeoutException innerException, Type awaitedTessageType, WaitTimeout timeout,
                                           IReadOnlyList<TessagesInFlightTracker.HandlingFailure> unobservedHandlingFailures,
                                           IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight)
   : TimeoutException(FormatMessage(awaitedTessageType, timeout, unobservedHandlingFailures, tessagesInFlight), innerException)
{
   static string FormatMessage(Type awaitedTessageType, WaitTimeout timeout, IReadOnlyList<TessagesInFlightTracker.HandlingFailure> unobservedHandlingFailures,
                               IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight)
   {
      var sb = new StringBuilder();
      sb.AppendLine(CultureInfo.InvariantCulture, $"No endpoint marked failed a tessage of type {awaitedTessageType.GetFullNameCompilable()}, or of a type assignable to it, within {timeout.Value}.");

      sb.Append(CultureInfo.InvariantCulture,
                $"""

                 ========== HANDLING FAILURES NOT AWAITED ({unobservedHandlingFailures.Count}) ==========
                 """);
      foreach(var failure in unobservedHandlingFailures)
         sb.AppendLine(CultureInfo.InvariantCulture,
                       $"""

                        --- {failure.TessageTypeName}, marked failed by {failure.EndpointId} ---
                        {failure.Exception}
                        """);

      var retriedTessages = tessagesInFlight.Where(it => it.LastHandlingAttemptFailures.Count > 0).ToList();
      sb.Append(CultureInfo.InvariantCulture,
                $"""

                 ========== TESSAGES BEING RETRIED ({retriedTessages.Count}) ==========
                 """);
      foreach(var tessage in retriedTessages)
         foreach(var (endpointId, exception) in tessage.LastHandlingAttemptFailures)
            sb.AppendLine(CultureInfo.InvariantCulture,
                          $"""

                           --- {tessage.TypeName} {tessage.TessageId}, being retried in {endpointId} after a handling attempt failed with ---
                           {exception}
                           """);

      return sb.ToString();
   }
}
