using System.Diagnostics;

namespace ScriptScenarios;

/// <summary>
/// The hunt's probe (flake-hunt/script-scenarios-thread-pool only): a log, in COMPZE_TEST_DIAGNOSTICS_DIRECTORY, of each time the test<br/>
/// process's thread pool took 200 ms or more to run a work item, of each scenario, each slow program run and each request the<br/>
/// stand-in servers got; and a folder, beside it, where the scenarios' pwsh scripts log when each of their reads started and ended.
/// </summary>
public static class Probe
{
   static readonly Lock Gate = new();

   /// <summary>The folder of the probe's logs: the test process's, and one for each pwsh process of a scenario.</summary>
   public static readonly string Folder = Path.Combine(Environment.GetEnvironmentVariable("COMPZE_TEST_DIAGNOSTICS_DIRECTORY") ?? Path.GetTempPath(), "script-scenarios-probe");

   static readonly string LogFile = Path.Combine(Folder, $"test-process-{Environment.ProcessId}.log");

   /// <summary>Whether the hunt runs the scenarios as they ran before the fix: on the thread xUnit runs a fact on.</summary>
   public static bool ScenariosOnTheThreadPool { get; } = Environment.GetEnvironmentVariable("SCRIPT_SCENARIOS_ON_THE_THREAD_POOL") == "true";

   static Probe()
   {
      Directory.CreateDirectory(Folder);
      ThreadPool.GetMinThreads(out var minimumWorkers, out _);
      Write($"test process started: {Environment.ProcessorCount} processors, the pool's minimum {minimumWorkers} workers, scenarios on the thread pool: {ScenariosOnTheThreadPool}");
      new Thread(WatchThePool) { IsBackground = true, Name = "The probe's watch of the thread pool" }.Start();
   }

   /// <summary>Starts the probe, once for the process.</summary>
   public static void Start() {}

   public static void Write(string what)
   {
      lock(Gate) File.AppendAllText(LogFile, $"{DateTime.Now:HH:mm:ss.fff} {what}{Environment.NewLine}");
   }

   static void WatchThePool()
   {
      while(true)
      {
         using var ran = new ManualResetEventSlim();
         var queuedAt = DateTime.Now;
         var waited = Stopwatch.StartNew();
         ThreadPool.UnsafeQueueUserWorkItem(_ => ran.Set(), null);
         if(!ran.Wait(200))
         {
            var threads = ThreadPool.ThreadCount;
            var pending = ThreadPool.PendingWorkItemCount;
            ran.Wait();
            Write($"pool stall: a work item queued at {queuedAt:HH:mm:ss.fff} ran after {waited.ElapsedMilliseconds} ms; at 200 ms the pool had {threads} threads and {pending} work items pending");
         }
         Thread.Sleep(100);
      }
   }
}
