using Compze.Internals.SystemCE;
using Compze.Internals.Testing.Performance;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.Internals.Testing.Specifications.Performance;

/// <summary>
/// The summary that <see cref="StopwatchCE.TimeExecutionThreaded"/> returns tells, in its text, how long all the iterations took<br/>
/// together, and how long one took on average.
/// </summary>
public class When_an_action_is_timed_on_several_threads
{
   const int Iterations = 4;
   readonly StopwatchCE.TimedThreadedExecutionSummary _summary = StopwatchCE.TimeExecutionThreaded(DoNothing, Iterations);

   [XF] public void the_summary_s_text_shows_the_total_time() =>
      LinesOfTheSummary().Must().Contain($"Total: {_summary.Total.FormatReadable()}");

   [XF] public void the_summary_s_text_shows_the_total_time_divided_by_the_iterations_as_the_average() =>
      LinesOfTheSummary().Must().Contain($"Average: {(_summary.Total / Iterations).FormatReadable()}");

   string[] LinesOfTheSummary() => _summary.ToString().ReplaceLineEndings("\n").Split('\n');

   static void DoNothing() {}
}
