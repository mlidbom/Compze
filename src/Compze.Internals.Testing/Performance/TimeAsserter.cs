using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using JetBrains.Annotations;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Internals.Testing.Performance;

public static partial class TimeAsserter
{
   const int MaxTriesLimit = 40;
   const int MaxTriesDefault = 10;

   static ILogger Log => CompzeLogger.For(typeof(TimeAsserter));

#pragma warning disable CA1068 // Magnus, topic 70 (2026-12-02): callers pass setup, teardown and retry overrides more rarely than the cancellation token.
   public static StopwatchCE.TimedExecutionSummary Execute([InstantHandle] Action action,
                                                           int iterations = 1,
                                                           TimeSpan? maxAverage = null,
                                                           TimeSpan? maxTotal = null,
                                                           string description = "",
                                                           CancellationToken cancellationToken = default,
                                                           uint maxTries = MaxTriesDefault,
                                                           [InstantHandle] Action? setup = null,
                                                           [InstantHandle] Action? tearDown = null) =>
      RunTheTriesInItsTurn(() => StopwatchCE.TimeExecution(action, iterations), iterations, maxAverage, maxTotal, description, setup, tearDown, maxTries, cancellationToken);

   public static StopwatchCE.TimedThreadedExecutionSummary ExecuteThreaded([InstantHandle] Action action,
                                                                           int iterations = 1,
                                                                           TimeSpan? maxAverage = null,
                                                                           TimeSpan? maxTotal = null,
                                                                           string description = "",
                                                                           CancellationToken cancellationToken = default,
                                                                           [InstantHandle] Action? setup = null,
                                                                           [InstantHandle] Action? tearDown = null,
                                                                           uint maxTries = MaxTriesDefault,
                                                                           int maxDegreeOfParallelism = -1) =>
      RunTheTriesInItsTurn(() => StopwatchCE.TimeExecutionThreaded(action, iterations, maxDegreeOfParallelism), iterations, maxAverage, maxTotal, description, setup, tearDown, maxTries, cancellationToken);

   public static StopwatchCE.TimedExecutionSummary ExecuteThreadedLowOverhead([InstantHandle] Action action,
                                                                              int iterations = 1,
                                                                              TimeSpan? maxAverage = null,
                                                                              TimeSpan? maxTotal = null,
                                                                              string description = "",
                                                                              CancellationToken cancellationToken = default,
                                                                              [InstantHandle] Action? setup = null,
                                                                              [InstantHandle] Action? tearDown = null,
                                                                              uint maxTries = MaxTriesDefault,
                                                                              int maxDegreeOfParallelism = -1) =>
      RunTheTriesInItsTurn(() => StopwatchCE.TimeExecutionThreadedLowOverhead(action, iterations, maxDegreeOfParallelism), iterations, maxAverage, maxTotal, description, setup, tearDown, maxTries, cancellationToken);

   public static async Task<StopwatchCE.TimedExecutionSummary> ExecuteAsync([InstantHandle] Func<Task> action,
                                                                            int iterations = 1,
                                                                            TimeSpan? maxAverage = null,
                                                                            TimeSpan? maxTotal = null,
                                                                            string description = "",
                                                                            CancellationToken cancellationToken = default,
                                                                            uint maxTries = MaxTriesDefault,
                                                                            [InstantHandle] Action? setup = null,
                                                                            [InstantHandle] Action? tearDown = null,
                                                                            [InstantHandle] Func<Task>? tearDownAsync = null) =>
      await RunTheTriesInItsTurnAsync(() => StopwatchCE.TimeExecutionAsync(action, iterations), iterations, maxAverage, maxTotal, description, setup, tearDown, maxTries, tearDownAsync, cancellationToken).caf();

#pragma warning restore CA1068

   ///<summary>Performance tests take turns, across every process on the machine: timings measured beside another performance test would measure<br/>
   /// the two of them.</summary>
   static readonly IProcessLock PerformanceTestTurn = IProcessLock.New(new FileInfo(Path.Combine(Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze")).FullName, "Compze.TimeAsserter.PerformanceTestTurn.lock")));

   ///<summary>How long a performance test waits for its turn: others may be queued ahead of it, each trying up to <see cref="MaxTriesLimit"/> times.</summary>
   static readonly WaitTimeout HowLongToWaitForTheTurn = WaitTimeout.Minutes(5);

   static TReturnValue RunTheTriesInItsTurn<TReturnValue>([InstantHandle] Func<TReturnValue> runScenario,
                                                     int iterations,
                                                     TimeSpan? maxAverage,
                                                     TimeSpan? maxTotal,
                                                     string description,
                                                     [InstantHandle] Action? setup,
                                                     [InstantHandle] Action? tearDown,
                                                     uint maxTries, CancellationToken cancellationToken) where TReturnValue : StopwatchCE.TimedExecutionSummary
   {
      using(PerformanceTestTurn.Take(TurnPurpose(description), HowLongToWaitForTheTurn, cancellationToken))
      {
         var assertion = TimeAssertion.Start(iterations, maxAverage, maxTotal, description, maxTries);
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            setup?.Invoke();
            try
            {
               var executionSummary = runScenario();
               if(assertion.KeptWithinTheLimits(executionSummary)) return executionSummary;
            }
            finally
            {
               tearDown?.Invoke();
            }

            cancellationToken.WaitHandle.WaitOne(assertion.PauseBeforeTheNextTry());
         }
      }
   }

   static async Task<TReturnValue> RunTheTriesInItsTurnAsync<TReturnValue>([InstantHandle] Func<Task<TReturnValue>> runScenario,
                                                                      int iterations,
                                                                      TimeSpan? maxAverage,
                                                                      TimeSpan? maxTotal,
                                                                      string description,
                                                                      [InstantHandle] Action? setup,
                                                                      [InstantHandle] Action? tearDown,
                                                                      uint maxTries,
                                                                      [InstantHandle] Func<Task>? tearDownAsync, CancellationToken cancellationToken) where TReturnValue : StopwatchCE.TimedExecutionSummary
   {
      using(await PerformanceTestTurn.TakeAsync(TurnPurpose(description), HowLongToWaitForTheTurn, cancellationToken).caf())
      {
         var assertion = TimeAssertion.Start(iterations, maxAverage, maxTotal, description, maxTries);
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            setup?.Invoke();
            try
            {
               var executionSummary = await runScenario().caf();
               if(assertion.KeptWithinTheLimits(executionSummary)) return executionSummary;
            }
            finally
            {
               if(tearDownAsync != null) await tearDownAsync().caf();
               else tearDown?.Invoke();
            }

            await Task.Delay(assertion.PauseBeforeTheNextTry(), cancellationToken).caf();
         }
      }
   }

   static string TurnPurpose(string description) => $"the performance test \"{description}\"";
}
