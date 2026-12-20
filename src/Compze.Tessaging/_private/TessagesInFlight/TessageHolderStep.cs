using System.Diagnostics;
using System.Globalization;

namespace Compze.Tessaging._private.TessagesInFlight;

///<summary>What a holder of tessages in flight is doing, with which of them, and since when: a sender's exactly-once delivery stream<br/>
/// posting the tessage at the head of its queue, for example, or an inbox running a tessage's handlers. The holder sets it at each step of its
/// work, and the testing host's wait for no tessages in flight shows it for each tessage still in flight, when the wait times out.</summary>
///<remarks>Setting it allocates nothing and takes no lock: each step is a constant, and nothing reads it until such a timeout. A read just<br/>
/// as the holder advances may pair a step with the next step's tessage or start time. A stalled holder stays on one step.</remarks>
sealed class TessageHolderStep
{
   string _step;
   TessageId? _tessageId;
   long _startedAt = Stopwatch.GetTimestamp();

   internal TessageHolderStep(string firstStep) => _step = firstStep;

   ///<summary>Starts timing <paramref name="step"/> for the specified tessage or for the holder as a whole.</summary>
   internal void StartStep(string step, TessageId? tessageId = null)
   {
      _step = step;
      _tessageId = tessageId;
      _startedAt = Stopwatch.GetTimestamp();
   }

   ///<summary>Reports the current step and its duration. Identifies the tessage blocking <paramref name="tessageId"/> when applicable.</summary>
   internal string Describe(TessageId tessageId)
   {
      var step = _step;
      var currentTessageId = _tessageId;
      var duration = $"for {Stopwatch.GetElapsedTime(_startedAt).TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)} s";
      return currentTessageId == null || currentTessageId == tessageId
                ? $"{step}, {duration}"
                : $"waiting behind tessage {currentTessageId}: {step}, {duration}";
   }
}
