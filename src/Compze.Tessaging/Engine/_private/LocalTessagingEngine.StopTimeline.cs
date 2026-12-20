using System.Diagnostics;
using System.Globalization;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Engine._private;

sealed partial class LocalTessagingEngine
{
   ///<summary>Records when each phase starts relative to the start of the stop for timeout diagnostics.</summary>
   sealed class StopTimeline
   {
      readonly long _stopStartTimestamp = Stopwatch.GetTimestamp();
      readonly IThreadShared<List<(TimeSpan StartOffset, string Phase)>> _phases;

      ///<summary>A timeline whose first phase, <paramref name="firstPhase"/>, began as the stop did.</summary>
      internal StopTimeline(string firstPhase) => _phases = IThreadShared.New(new List<(TimeSpan, string)> { (TimeSpan.Zero, firstPhase) });

      ///<summary>The phase that began last.</summary>
      internal string CurrentPhase => _phases.Locked(it => it[^1].Phase);

      internal void RecordPhaseStart(string phase)
      {
         var startOffset = Stopwatch.GetElapsedTime(_stopStartTimestamp);
         _phases.Locked(it => it.Add((startOffset, phase)));
      }

      ///<summary>Each phase, with the milliseconds after the stop's beginning at which it began: the current phase by reference, since<br/>
      /// what describes the stop names it already.</summary>
      internal string Describe() => _phases.Locked(it =>
         $"Its phases began, in milliseconds after the stop began: {string.Join("; ", it.Select((phase, index) => $"{Milliseconds(phase.StartOffset)} {(index == it.Count - 1 ? "the phase it is still in" : phase.Phase)}"))}.");

      static string Milliseconds(TimeSpan time) => time.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
   }
}
