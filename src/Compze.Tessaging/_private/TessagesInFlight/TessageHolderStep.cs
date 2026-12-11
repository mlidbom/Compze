using System.Diagnostics;
using System.Globalization;

namespace Compze.Tessaging._private.TessagesInFlight;

///<summary>What a holder of tessages in flight is doing, with which of them, and since when: a sender's exactly-once delivery stream<br/>
/// posting the tessage at the head of its line, say, or an inbox running a tessage's handlers. The holder sets it at each step of its<br/>
/// work, and the testing host's wait for no tessages in flight shows it for each tessage still in flight, when the wait times out.</summary>
///<remarks>Setting it allocates nothing and takes no lock: each step is a constant, and nothing reads it until such a timeout. A read just<br/>
/// as the holder moves on may pair a step with the next one's tessage or start. A holder that stalls, which is what the timeout tells<br/>
/// of, doesn't move on.</remarks>
sealed class TessageHolderStep
{
   string _step;
   TessageId? _tessageId;
   long _startedAt = Stopwatch.GetTimestamp();

   internal TessageHolderStep(string firstStep) => _step = firstStep;

   ///<summary>The holder began <paramref name="step"/>, with the tessage <paramref name="tessageId"/>, or with none of those it holds.</summary>
   internal void Began(string step, TessageId? tessageId = null)
   {
      _step = step;
      _tessageId = tessageId;
      _startedAt = Stopwatch.GetTimestamp();
   }

   ///<summary>What the holder is doing, told of <paramref name="tessageId"/>, one of the tessages it holds: such as "posting it to the<br/>
   /// receiver, for 9.8 s", or, while the holder is busy with another, "waiting behind tessage …, which it is posting…".</summary>
   internal string DescribedFor(TessageId tessageId)
   {
      var step = _step;
      var stepsTessageId = _tessageId;
      var duration = $"for {Stopwatch.GetElapsedTime(_startedAt).TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)} s";
      return stepsTessageId == null || stepsTessageId == tessageId
                ? $"{step}, {duration}"
                : $"waiting behind tessage {stepsTessageId}: {step}, {duration}";
   }
}
