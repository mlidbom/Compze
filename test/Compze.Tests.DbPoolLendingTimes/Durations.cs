using System.Diagnostics;
using System.Globalization;
using Compze.Threading.ResourceAccess;

namespace Compze.Tests.DbPoolLendingTimes;

///<summary>How long each of a kind of call took, such as a new pool's first reservation, from which <see cref="Report"/> gives the percentiles.<br/>
/// Several threads may add to it at once.</summary>
sealed class Durations
{
   readonly string _ofWhat;
   readonly IThreadShared<List<TimeSpan>> _taken = IThreadShared.New(new List<TimeSpan>());

   internal Durations(string ofWhat) => _ofWhat = ofWhat;

   internal int Count => _taken.Locked(it => it.Count);

   ///<summary>Runs <paramref name="call"/> and adds how long it took.</summary>
   internal void Time(Action call) => Time(() =>
   {
      call();
      return 0;
   });

   ///<summary>Runs <paramref name="call"/> and adds how long it took.</summary>
   internal TResult Time<TResult>(Func<TResult> call)
   {
      var stopwatch = Stopwatch.StartNew();
      var result = call();
      Add(stopwatch.Elapsed);
      return result;
   }

   void Add(TimeSpan taken) => _taken.Locked(it => it.Add(taken));

   ///<summary>A line of the report: what was timed, how many times, and the median, 95th and 99th percentile and longest time, in milliseconds.</summary>
   internal string Report()
   {
      List<TimeSpan> sorted = _taken.Locked(it => it.Order().ToList());
      if(sorted.Count == 0) return $"{_ofWhat,-48} none";
      return $"{_ofWhat,-48} {sorted.Count,6} {Milliseconds(Percentile(0.50)),9} {Milliseconds(Percentile(0.95)),9} {Milliseconds(Percentile(0.99)),9} {Milliseconds(sorted[^1]),9}";

      TimeSpan Percentile(double fraction) => sorted[(int)Math.Ceiling(fraction * sorted.Count) - 1];
      static string Milliseconds(TimeSpan taken) => taken.TotalMilliseconds.ToString("F1", CultureInfo.InvariantCulture);
   }

   internal static string ReportHeader => $"{"",-48} {"count",6} {"median",9} {"95%",9} {"99%",9} {"longest",9}";
}
