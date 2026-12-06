using System.Globalization;
using System.Text;
using Compze.Internals.SystemCE.ReflectionCE;
using Compze.Threading;
using Compze.Threading.Exceptions;
using Compze.Tessaging._internal.TessagesInFlight;

namespace Compze.Tessaging._private.TessagesInFlight;

///<summary>No endpoint marked failed a tessage of the type a test awaited the failure of within the time it waited<br/>
/// (<see cref="TessagesInFlightTracker.AwaitHandlingFailureAsync"/>). It tells what failed instead, and which tessages are still<br/>
/// being tried again, as when a retry policy has yet to give up.</summary>
class AwaitHandlingFailureTimeoutException(AwaitingConditionTimeoutException innerException, Type awaitedTessageType, WaitTimeout timeout,
                                           IReadOnlyList<TessagesInFlightTracker.HandlingFailure> handlingFailuresNotAwaited,
                                           IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight)
   : TimeoutException(FormatMessage(awaitedTessageType, timeout, handlingFailuresNotAwaited, tessagesInFlight), innerException)
{
   static string FormatMessage(Type awaitedTessageType, WaitTimeout timeout, IReadOnlyList<TessagesInFlightTracker.HandlingFailure> handlingFailuresNotAwaited,
                               IReadOnlyList<TessagesInFlightTracker.InFlightTessage> tessagesInFlight)
   {
      var sb = new StringBuilder();
      sb.AppendLine(CultureInfo.InvariantCulture, $"No endpoint marked failed a tessage of type {awaitedTessageType.GetFullNameCompilable()}, or of a type assignable to it, within {timeout.Value}.");

      sb.Append(CultureInfo.InvariantCulture,
                $"""

                 ========== HANDLING FAILURES NOT AWAITED ({handlingFailuresNotAwaited.Count}) ==========
                 """);
      foreach(var failure in handlingFailuresNotAwaited)
         sb.AppendLine(CultureInfo.InvariantCulture,
                       $"""

                        --- {failure.TessageTypeName}, marked failed by {failure.EndpointId} ---
                        {failure.Exception}
                        """);

      var tessagesBeingTriedAgain = tessagesInFlight.Where(it => it.LastFailedTries.Count > 0).ToList();
      sb.Append(CultureInfo.InvariantCulture,
                $"""

                 ========== TESSAGES BEING TRIED AGAIN ({tessagesBeingTriedAgain.Count}) ==========
                 """);
      foreach(var tessage in tessagesBeingTriedAgain)
         foreach(var (endpointId, exception) in tessage.LastFailedTries)
            sb.AppendLine(CultureInfo.InvariantCulture,
                          $"""

                           --- {tessage.TypeName} {tessage.TessageId}, being tried again in {endpointId}, after a try that failed with ---
                           {exception}
                           """);

      return sb.ToString();
   }
}
