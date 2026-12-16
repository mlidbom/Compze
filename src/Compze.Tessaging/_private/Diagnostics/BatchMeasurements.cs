using System.Collections.Concurrent;
using System.Diagnostics;

namespace Compze.Tessaging._private.Diagnostics;

static class BatchMeasurements
{
   static readonly ConcurrentQueue<(string Step, int Rows, double Milliseconds)> Steps = new();

   internal static long Start() => Stopwatch.GetTimestamp();

   internal static void End(string step, int rows, long start) =>
      Steps.Enqueue((step, rows, Stopwatch.GetElapsedTime(start).TotalMilliseconds));

   internal static string Take()
   {
      var measured = Steps.ToArray();
      Steps.Clear();
      return string.Join("|", measured.GroupBy(it => it.Step).OrderBy(it => it.Key)
                                     .Select(it => $"{it.Key} {it.Count()} batches {it.Sum(step => step.Rows)} rows {it.Sum(step => step.Milliseconds):F2} ms"));
   }
}
