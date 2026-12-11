namespace ScriptScenarios;

/// <summary>
/// The base of the scripts' specifications whose scenario runs on a throwaway repository: each level's constructor adds to the set-up<br/>
/// of its <typeparamref name="TScenarioRepository"/> with <see cref="Given"/>, and <see cref="Run"/> runs a script or a DevScripts<br/>
/// command on the repository, whose outcome the class's facts assert on.
/// </summary>
/// <remarks>
/// The scenario is set up and run once for all of its class's facts, before the first of them, and its repository is deleted as<br/>
/// soon as it has run. Hence set-up given to <see cref="Given"/>, to run then, rather than done in the constructors, which xUnit runs<br/>
/// again for each fact.
/// </remarks>
public abstract class ScenarioSpecification<TScenarioRepository, TOutcome> : ScenarioSpecification<TOutcome> where TScenarioRepository : IDisposable, new()
{
   readonly List<Action<TScenarioRepository>> _setUp = [];

   /// <summary>Adds <paramref name="setUp"/> to the scenario's set-up, after what the levels above added.</summary>
   protected void Given(Action<TScenarioRepository> setUp) => _setUp.Add(setUp);

   /// <summary>Runs the script or command the scenario is about on the repository, once it is set up.</summary>
   protected abstract TOutcome Run(TScenarioRepository repository);

   protected sealed override TOutcome RunTheScenario()
   {
      using var repository = new TScenarioRepository();
      foreach(var setUp in _setUp) setUp(repository);
      return Run(repository);
   }
}
