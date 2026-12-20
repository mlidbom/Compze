using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using JetBrains.Annotations;
using Compze.Threading;
using Compze.Threading.Interprocess;

namespace Compze.Internals.Testing.Performance;

public static partial class TimeAsserter
{
   const int MaxAttemptLimit = 40;
   const int DefaultMaxAttempts = 10;

   static ILogger Log => CompzeLogger.For(typeof(TimeAsserter));

#pragma warning disable CA1068 // Magnus, topic 70 (2026-12-02): callers pass setup, teardown and retry overrides more rarely than the cancellation token.
   public static StopwatchBX.TimedExecutionSummary Execute([InstantHandle] Action action,
                                                           int iterations = 1,
                                                           TimeSpan? maxAverage = null,
                                                           TimeSpan? maxTotal = null,
                                                           string description = "",
                                                           CancellationToken cancellationToken = default,
                                                           uint maxAttempts = DefaultMaxAttempts,
                                                           [InstantHandle] Action? setup = null,
                                                           [InstantHandle] Action? tearDown = null) =>
      RunAttemptsUnderLock(() => StopwatchBX.TimeExecution(action, iterations), iterations, maxAverage, maxTotal, description, setup, tearDown, maxAttempts, cancellationToken);

   public static StopwatchBX.TimedThreadedExecutionSummary ExecuteThreaded([InstantHandle] Action action,
                                                                           int iterations = 1,
                                                                           TimeSpan? maxAverage = null,
                                                                           TimeSpan? maxTotal = null,
                                                                           string description = "",
                                                                           CancellationToken cancellationToken = default,
                                                                           [InstantHandle] Action? setup = null,
                                                                           [InstantHandle] Action? tearDown = null,
                                                                           uint maxAttempts = DefaultMaxAttempts,
                                                                           int maxDegreeOfParallelism = -1) =>
      RunAttemptsUnderLock(() => StopwatchBX.TimeExecutionThreaded(action, iterations, maxDegreeOfParallelism), iterations, maxAverage, maxTotal, description, setup, tearDown, maxAttempts, cancellationToken);

   public static StopwatchBX.TimedExecutionSummary ExecuteThreadedLowOverhead([InstantHandle] Action action,
                                                                              int iterations = 1,
                                                                              TimeSpan? maxAverage = null,
                                                                              TimeSpan? maxTotal = null,
                                                                              string description = "",
                                                                              CancellationToken cancellationToken = default,
                                                                              [InstantHandle] Action? setup = null,
                                                                              [InstantHandle] Action? tearDown = null,
                                                                              uint maxAttempts = DefaultMaxAttempts,
                                                                              int maxDegreeOfParallelism = -1) =>
      RunAttemptsUnderLock(() => StopwatchBX.TimeExecutionThreadedLowOverhead(action, iterations, maxDegreeOfParallelism), iterations, maxAverage, maxTotal, description, setup, tearDown, maxAttempts, cancellationToken);

   public static async Task<StopwatchBX.TimedExecutionSummary> ExecuteAsync([InstantHandle] Func<Task> action,
                                                                            int iterations = 1,
                                                                            TimeSpan? maxAverage = null,
                                                                            TimeSpan? maxTotal = null,
                                                                            string description = "",
                                                                            CancellationToken cancellationToken = default,
                                                                            uint maxAttempts = DefaultMaxAttempts,
                                                                            [InstantHandle] Action? setup = null,
                                                                            [InstantHandle] Action? tearDown = null,
                                                                            [InstantHandle] Func<Task>? tearDownAsync = null) =>
      await RunAttemptsUnderLockAsync(() => StopwatchBX.TimeExecutionAsync(action, iterations), iterations, maxAverage, maxTotal, description, setup, tearDown, maxAttempts, tearDownAsync, cancellationToken).caf();

#pragma warning restore CA1068

   ///<summary>Performance tests take turns, across every process on the machine: timings measured beside another performance test would measure<br/>
   /// the two of them.</summary>
   static readonly IProcessLock PerformanceTestTurn = IProcessLock.New(new FileInfo(Path.Combine(Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze")).FullName, "Compze.TimeAsserter.PerformanceTestTurn.lock")));

   ///<summary>How long a performance test waits for its turn: others may be queued ahead of it, each trying up to <see cref="MaxAttemptLimit"/> times.</summary>
   static readonly WaitTimeout PerformanceTestLockTimeout = WaitTimeout.Minutes(5);

   static TReturnValue RunAttemptsUnderLock<TReturnValue>([InstantHandle] Func<TReturnValue> runScenario,
                                                     int iterations,
                                                     TimeSpan? maxAverage,
                                                     TimeSpan? maxTotal,
                                                     string description,
                                                     [InstantHandle] Action? setup,
                                                     [InstantHandle] Action? tearDown,
                                                     uint maxAttempts, CancellationToken cancellationToken) where TReturnValue : StopwatchBX.TimedExecutionSummary
   {
      using(PerformanceTestTurn.Take(TurnPurpose(description), PerformanceTestLockTimeout, cancellationToken))
      {
         var assertion = TimeAssertion.Start(iterations, maxAverage, maxTotal, description, maxAttempts);
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            setup?.Invoke();
            try
            {
               var executionSummary = runScenario();
               if(assertion.IsWithinLimits(executionSummary)) return executionSummary;
            }
            finally
            {
               tearDown?.Invoke();
            }

            cancellationToken.WaitHandle.WaitOne(assertion.GetRetryDelay());
         }
      }
   }

   static async Task<TReturnValue> RunAttemptsUnderLockAsync<TReturnValue>([InstantHandle] Func<Task<TReturnValue>> runScenario,
                                                                      int iterations,
                                                                      TimeSpan? maxAverage,
                                                                      TimeSpan? maxTotal,
                                                                      string description,
                                                                      [InstantHandle] Action? setup,
                                                                      [InstantHandle] Action? tearDown,
                                                                      uint maxAttempts,
                                                                      [InstantHandle] Func<Task>? tearDownAsync, CancellationToken cancellationToken) where TReturnValue : StopwatchBX.TimedExecutionSummary
   {
      using(await PerformanceTestTurn.TakeAsync(TurnPurpose(description), PerformanceTestLockTimeout, cancellationToken).caf())
      {
         var assertion = TimeAssertion.Start(iterations, maxAverage, maxTotal, description, maxAttempts);
         while(true)
         {
            cancellationToken.ThrowIfCancellationRequested();
            setup?.Invoke();
            try
            {
               var executionSummary = await runScenario().caf();
               if(assertion.IsWithinLimits(executionSummary)) return executionSummary;
            }
            finally
            {
               if(tearDownAsync != null) await tearDownAsync().caf();
               else tearDown?.Invoke();
            }

            await Task.Delay(assertion.GetRetryDelay(), cancellationToken).caf();
         }
      }
   }

   static string TurnPurpose(string description) => $"the performance test \"{description}\"";
}
