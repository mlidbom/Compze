using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;

namespace Compze.Tessaging._private.Diagnostics;

//wip: a throwaway diagnostic of the counter-lock build's SQL Server slowdown. Removed once it is found.
static class WipStepTimings
{
   static readonly ConcurrentDictionary<string, (long Count, long Ticks, long Items)> Totals = new();
   static readonly ConcurrentQueue<(long At, string Step, long Ticks, int Items)> Events = new();
   static readonly bool On = Environment.GetEnvironmentVariable("COMPZE_WIP_STEP_TIMINGS") is { Length: > 0 };
   static readonly Lock Writing = new();
   static int _written;

   internal static long Start() => On ? Stopwatch.GetTimestamp() : 0;

   internal static void Stop(string step, long started, int items = 1)
   {
      if(!On) return;
      var now = Stopwatch.GetTimestamp();
      var ticks = now - started;
      Totals.AddOrUpdate(step, _ => (1, ticks, items), (_, it) => (it.Count + 1, it.Ticks + ticks, it.Items + items));
      Events.Enqueue((now, step, ticks, items));
   }

   internal static void Write()
   {
      if(!On) return;
      lock(Writing)
      {
         if(Totals.IsEmpty) return;
         var lines = Totals.OrderBy(it => it.Key).Select(it => $"{it.Key}|count {it.Value.Count}|ms {it.Value.Ticks * 1000.0 / Stopwatch.Frequency:F0}|items {it.Value.Items}|ms each {it.Value.Ticks * 1000.0 / Stopwatch.Frequency / it.Value.Count:F2}|items each {(double)it.Value.Items / it.Value.Count:F1}");
         var path = Environment.GetEnvironmentVariable("COMPZE_WIP_STEP_TIMINGS")!;
         File.AppendAllLines(path, ["== " + (_written + 1) + " " + DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), ..lines]);
         var events = Events.ToArray();
         File.WriteAllLines($"{path}.{++_written}.events", events.Select(it => string.Create(CultureInfo.InvariantCulture, $"{it.At * 1000.0 / Stopwatch.Frequency:F3}|{it.Step}|{it.Ticks * 1000.0 / Stopwatch.Frequency:F3}|{it.Items}")));
         Totals.Clear();
         Events.Clear();
      }
   }
}
