using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.Tessaging.Typermedia;

namespace Compze.Tests.AcrossMachines.Lab;

///<summary>Sends rounds of <see cref="RemoteLabTuery"/> to <see cref="LabEndpoint"/> on another machine.<br/>
/// Each line reports response time and machine or the failure and elapsed time. The caller supplies<br/>
/// a direct connection or discovers the endpoint through the lab registry.</summary>
sealed class Conversation
{
   readonly IRemotableTypermediaNavigator _navigator;
   readonly ConversationOptions _options;
   readonly ConcurrentDictionary<string, Exception> _firstFailuresByKind = new();

   public Conversation(IRemotableTypermediaNavigator navigator, ConversationOptions options)
   {
      _navigator = navigator;
      _options = options;
   }

   ///<summary>Runs successive rounds for the configured duration.</summary>
   public async Task RunAsync()
   {
      var elapsed = Stopwatch.StartNew();
      for(var round = 1; _options.Duration is not {} duration || elapsed.Elapsed < duration; round++)
      {
         var thisRound = round;
         await Task.WhenAll(Enumerable.Range(1, _options.TueriesPerRound).Select(numberInRound => SendTueryAndReportAsync($"{thisRound}.{numberInRound}")));
         await Task.Delay(_options.PauseBetweenRounds);
      }
   }

   async Task SendTueryAndReportAsync(string tueryNumber)
   {
      var tueryTimer = Stopwatch.StartNew();
      try
      {
         var response = await _navigator.GetAsync(new RemoteLabTuery(_options.ResponsePayloadCharacters, _options.ResponseDelay), deadline: _options.NewTueryDeadline);
         LabReport.WriteLine($"tuery {tueryNumber} received a response from {response.AnsweredByMachine} in {LabReport.FormatElapsedMilliseconds(tueryTimer)} ms, carrying {response.Payload.Length} characters");
      }
#pragma warning disable CA1031 // Whatever a tuery fails with is what the lab exists to observe: it is reported, and the conversation goes on to see what the next tuery experiences.
      catch(Exception failure)
#pragma warning restore CA1031
      {
         LabReport.WriteLine($"tuery {tueryNumber} FAILED after {LabReport.FormatElapsedMilliseconds(tueryTimer)} ms: {FormatFailureSummary(failure)}");
         ReportFirstFailureDetails(failure);
      }
   }

   ///<summary>The failure and what caused it, innermost last, each as its type and the first line of its message.</summary>
   static string FormatFailureSummary(Exception failure)
   {
      var exceptionChain = new List<string>();
      for(var current = failure; current != null; current = current.InnerException)
         exceptionChain.Add($"{current.GetType().Name}: {current.Message.ReplaceLineEndings("\n").Split('\n')[0]}");
      return string.Join(" <- ", exceptionChain);
   }

   void ReportFirstFailureDetails(Exception failure)
   {
      if(_firstFailuresByKind.TryAdd(FormatFailureSummary(failure), failure)) LabReport.WriteLine($"the first failure of that kind, in full:{Environment.NewLine}{failure}");
   }
}
