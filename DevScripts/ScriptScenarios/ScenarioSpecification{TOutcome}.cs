using System.Collections.Concurrent;
using Compze.Threading.Tasks;
using Xunit;

namespace ScriptScenarios;

/// <summary>
/// The base of the scripts' specifications. Each specification class is a scenario, which <see cref="RunTheScenario"/> runs, and<br/>
/// whose <see cref="Outcome"/> the class's facts assert on.
/// </summary>
/// <remarks>
/// A scenario takes seconds: it starts PowerShell, git and MSBuild, and waits for each. So it runs once for all of its class's facts,<br/>
/// before the first of them, on a thread of its own, which xUnit awaits in <see cref="InitializeAsync"/>.
/// </remarks>
/// <remarks>
/// On the thread xUnit runs a fact on, a thread-pool thread, a scenario would block that thread for all its seconds of waiting, and<br/>
/// xUnit runs as many facts at once as the machine has processors, as many threads as the pool keeps ready. The servers that stand<br/>
/// in for GitHub and the package feeds, which run in the test process, then had no thread to answer a script's read with until the<br/>
/// pool added one, which it does when the processors are busy only after a second for each thread it has. On CI's Windows runners<br/>
/// reads were answered 3 s and more late, and failed (CI runs 48788059135, 48795023926, 48800469110 and 48805197963, 2026-12-11).
/// </remarks>
public abstract class ScenarioSpecification<TOutcome> : IAsyncLifetime
{
   /// <summary>
   /// Each class's run of its scenario, by the class. xUnit runs a class's facts one at a time, so only the first fact of a class<br/>
   /// starts its run.
   /// </summary>
   static readonly ConcurrentDictionary<Type, Task<TOutcome>> RunOfEachScenario = new();

   /// <summary>What <see cref="RunTheScenario"/> gave, which <see cref="InitializeAsync"/> sets before each fact.</summary>
   protected TOutcome Outcome { get; private set; } = default!;

   /// <summary>Runs the scenario, and gives what the class's facts assert on. Run once for the class, on a thread of its own.</summary>
   protected abstract TOutcome RunTheScenario();

   static ScenarioSpecification() => Probe.Start();

   /// <summary>Runs the scenario on a thread of its own, unless an earlier fact of the class did, and sets the <see cref="Outcome"/>.</summary>
   public async ValueTask InitializeAsync()
   {
      if(Probe.ScenariosOnTheThreadPool)
      {
         Outcome = RunOfEachScenario.GetOrAdd(GetType(), _ => Task.FromResult(RunTheScenarioProbed())).Result;
         return;
      }

      Outcome = await RunOfEachScenario.GetOrAdd(GetType(), _ => Task.RunOnDedicatedThreadAsync(RunTheScenarioProbed));
   }

   TOutcome RunTheScenarioProbed()
   {
      var name = GetType().FullName![(GetType().Namespace!.Length + 1)..];
      Probe.Write($"scenario started: {name}, on a thread of the pool: {Thread.CurrentThread.IsThreadPoolThread}");
      var took = System.Diagnostics.Stopwatch.StartNew();
      try { return RunTheScenario(); }
      finally { Probe.Write($"scenario ended after {took.ElapsedMilliseconds} ms: {name}"); }
   }

   public ValueTask DisposeAsync()
   {
      GC.SuppressFinalize(this);
      return ValueTask.CompletedTask;
   }
}
