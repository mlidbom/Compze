using System.Diagnostics;
using System.Globalization;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Engine._private;

sealed partial class LocalTessagingEngine
{
   ///<summary>The phases of the engine's stop in the order they began, each with how long after the stop began it did: what a stop<br/>
   /// that overran its time tells of where that time went.</summary>
   sealed class StopTimeline
   {
      readonly long _stopBegan = Stopwatch.GetTimestamp();
      readonly IThreadShared<List<(TimeSpan Began, string Phase)>> _phases;

      ///<summary>A timeline whose first phase, <paramref name="firstPhase"/>, began as the stop did.</summary>
      internal StopTimeline(string firstPhase) => _phases = IThreadShared.New(new List<(TimeSpan, string)> { (TimeSpan.Zero, firstPhase) });

      ///<summary>The phase that began last.</summary>
      internal string CurrentPhase => _phases.Locked(it => it[^1].Phase);

      internal void Began(string phase)
      {
         var began = Stopwatch.GetElapsedTime(_stopBegan);
         _phases.Locked(it => it.Add((began, phase)));
      }

      ///<summary>Each phase, with the milliseconds after the stop's beginning at which it began: the current phase by reference, since<br/>
      /// what describes the stop names it already.</summary>
      internal string Describe() => _phases.Locked(it =>
         $"Its phases began, in milliseconds after the stop began: {string.Join("; ", it.Select((phase, index) => $"{Milliseconds(phase.Began)} {(index == it.Count - 1 ? "the phase it is still in" : phase.Phase)}"))}.");

      static string Milliseconds(TimeSpan time) => time.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture);
   }
}
