using System.Collections.Concurrent;

namespace ScriptScenarios;

/// <summary>
/// The base of the scripts' specifications. Each specification class is a scenario: each level's constructor adds to the set-up<br/>
/// of its <typeparamref name="TScenarioRepository"/> with <see cref="Given"/>, and <see cref="Run"/> runs a script or a DevScripts<br/>
/// command on the repository, whose <see cref="Outcome"/> the class's facts assert on.
/// </summary>
/// <remarks>
/// A scenario takes seconds: it builds a git repository, and the scripts start PowerShell, git and MSBuild. So it is set up and<br/>
/// run once for all of its class's facts, when the first of them reads the <see cref="Outcome"/>, and its repository is deleted<br/>
/// as soon as it has run. Hence set-up given to <see cref="Given"/>, to run then, rather than done in the constructors, which<br/>
/// xUnit runs again for each fact.
/// </remarks>
public abstract class ScenarioSpecification<TScenarioRepository, TOutcome> where TScenarioRepository : IDisposable, new()
{
   static readonly ConcurrentDictionary<Type, Lazy<TOutcome>> OutcomeOfEachScenario = new();

   readonly List<Action<TScenarioRepository>> _setUp = [];

   /// <summary>What <see cref="Run"/> gave, running the scenario on its first read.</summary>
   protected TOutcome Outcome => OutcomeOfEachScenario.GetOrAdd(GetType(), _ => new Lazy<TOutcome>(RunTheScenario)).Value;

   /// <summary>Adds <paramref name="setUp"/> to the scenario's set-up, after what the levels above added.</summary>
   protected void Given(Action<TScenarioRepository> setUp) => _setUp.Add(setUp);

   /// <summary>Runs the script or command the scenario is about on the repository, once it is set up.</summary>
   protected abstract TOutcome Run(TScenarioRepository repository);

   TOutcome RunTheScenario()
   {
      using var repository = new TScenarioRepository();
      foreach(var setUp in _setUp) setUp(repository);
      return Run(repository);
   }
}
