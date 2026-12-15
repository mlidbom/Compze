using System.Collections.Concurrent;
using System.Diagnostics;

namespace Compze.Tessaging._private.Diagnostics;

//wip: a throwaway diagnostic of the counter-lock build's SQL Server slowdown. Removed once it is found.
static class WipStepTimings
{
   static readonly ConcurrentDictionary<string, (long Count, long Ticks, long Items)> Totals = new();
   static readonly bool On = Environment.GetEnvironmentVariable("COMPZE_WIP_STEP_TIMINGS") is { Length: > 0 };

   internal static long Start() => On ? Stopwatch.GetTimestamp() : 0;

   internal static void Stop(string step, long started, int items = 1)
   {
      if(!On) return;
      var ticks = Stopwatch.GetTimestamp() - started;
      Totals.AddOrUpdate(step, _ => (1, ticks, items), (_, it) => (it.Count + 1, it.Ticks + ticks, it.Items + items));
   }

   internal static void Write()
   {
      if(!On) return;
      var lines = Totals.OrderBy(it => it.Key).Select(it => $"{it.Key}|count {it.Value.Count}|ms {it.Value.Ticks * 1000.0 / Stopwatch.Frequency:F0}|items {it.Value.Items}|ms each {it.Value.Ticks * 1000.0 / Stopwatch.Frequency / it.Value.Count:F2}|items each {(double)it.Value.Items / it.Value.Count:F1}");
      File.AppendAllLines(Environment.GetEnvironmentVariable("COMPZE_WIP_STEP_TIMINGS")!, ["== " + DateTime.Now.ToString("HH:mm:ss.fff"), ..lines]);
      Totals.Clear();
   }
}
