using Compze.Must;
using Compze.xUnitBDD;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.HttpReads;

/// <summary>
/// The server takes longer to respond than the timeout of <c>InvokeHttpRead</c> allows. A request to nuget.org<br/>
/// timed out during the Create Releases pack job on 2026-12-11, causing the job to fail.
/// </summary>
public abstract class When_a_read_gets_no_response_within_its_timeout : ScenarioSpecification<HttpReadRun>
{
   /// <summary>The number of initial responses to delay.</summary>
   private protected abstract int DelayedResponseCount { get; }

   protected override HttpReadRun RunScenario() => HttpReadRun.RunWithDelayedResponses(DelayedResponseCount);

   public class and_the_second_read_gets_a_response_in_time : When_a_read_gets_no_response_within_its_timeout
   {
      private protected override int DelayedResponseCount => 1;

      [XF] public void it_reads_twice() => Outcome.RequestCount.Must().Be(2);

      [XF] public void it_returns_the_response_to_the_second_read() => Outcome.Returned.Must().Be("response to read 2");

      [XF] public void it_warns_once_that_the_read_of_the_url_timed_out_and_retries_in_5_s() =>
         Outcome.Warnings.Must().Satisfy(warnings => warnings.Count == 1 && warnings[0].StartsWith($"{Outcome.Url} timed out (", StringComparison.Ordinal) && warnings[0].EndsWith("): retrying in 5 s.", StringComparison.Ordinal));
   }

   public class and_every_response_is_late : When_a_read_gets_no_response_within_its_timeout
   {
      private protected override int DelayedResponseCount => int.MaxValue;

      [XF] public void it_reads_five_times() => Outcome.RequestCount.Must().Be(5);

      [XF] public void it_fails_with_the_timeout_of_the_last_read() =>
         Outcome.Failure.Must().Satisfy(failure => failure != null && failure.Contains("HttpClient.Timeout of 1 seconds elapsing", StringComparison.Ordinal));

      [XF] public void it_warns_after_each_read_but_the_last_that_the_read_of_the_url_timed_out() =>
         Outcome.Warnings.Must().Satisfy(warnings => warnings.Count == 4 && warnings.All(it => it.StartsWith($"{Outcome.Url} timed out (", StringComparison.Ordinal)));

      [XF] public void its_warnings_say_it_retries_in_5_10_15_and_15_s_as_after_a_server_error() =>
         Outcome.Warnings.Select(GetRetryMessage).Must().SequenceEqual(["retrying in 5 s.", "retrying in 10 s.", "retrying in 15 s.", "retrying in 15 s."]);

      /// <summary>The end of a warning, after its last <c>": "</c>, such as <c>retrying in 5 s.</c></summary>
      static string GetRetryMessage(string warning) => warning[(warning.LastIndexOf(": ", StringComparison.Ordinal) + 2)..];
   }
}
