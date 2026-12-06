using System.Collections.Concurrent;
using ReleaseScripts.Specifications.Scenarios;

namespace ReleaseScripts.Specifications;

/// <summary>
/// The base of the release scripts' specifications. Each specification class is a scenario: each level's constructor adds to the<br/>
/// set-up of its <see cref="ScenarioRepository"/> with <see cref="Given"/>, and <see cref="Run"/> runs a release script on the<br/>
/// repository, whose <see cref="Outcome"/> the class's facts assert on.
/// </summary>
/// <remarks>
/// A scenario takes seconds: it builds a git repository, and the scripts start PowerShell, git and MSBuild. So it is set up and<br/>
/// run once for all of its class's facts, when the first of them reads the <see cref="Outcome"/>, and its repository is deleted<br/>
/// as soon as it has run. Hence set-up given to <see cref="Given"/>, to run then, rather than done in the constructors, which<br/>
/// xUnit runs again for each fact.
/// </remarks>
public abstract class ScenarioSpecification<TOutcome>
{
   static readonly ConcurrentDictionary<Type, Lazy<TOutcome>> OutcomeOfEachScenario = new();

   readonly List<Action<ScenarioRepository>> _setUp = [];

   /// <summary>What <see cref="Run"/> gave, running the scenario on its first read.</summary>
   protected TOutcome Outcome => OutcomeOfEachScenario.GetOrAdd(GetType(), _ => new Lazy<TOutcome>(RunTheScenario)).Value;

   /// <summary>Adds <paramref name="setUp"/> to the scenario's set-up, after what the levels above added.</summary>
   protected void Given(Action<ScenarioRepository> setUp) => _setUp.Add(setUp);

   /// <summary>Runs the release script the scenario is about on the repository, once it is set up.</summary>
   protected abstract TOutcome Run(ScenarioRepository repository);

   TOutcome RunTheScenario()
   {
      using var repository = new ScenarioRepository();
      foreach(var setUp in _setUp) setUp(repository);
      return Run(repository);
   }
}
