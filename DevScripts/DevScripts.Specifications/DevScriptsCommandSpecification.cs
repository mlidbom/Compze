using DevScripts.Specifications.Scenarios;
using ScriptScenarios;

namespace DevScripts.Specifications;

/// <summary>
/// The base of DevScripts' specifications: scenarios on which a DevScripts command, <see cref="CommandLine"/>, runs as a person runs<br/>
/// it in Compze, whose <see cref="CommandOutcome"/> the facts assert on.
/// </summary>
public abstract class DevScriptsCommandSpecification : ScenarioSpecification<ScenarioRepository, CommandOutcome>
{
   /// <summary>The command the scenario runs, such as <c>C-Rename-Project -Old Compze.Library -New Compze.Renamed</c>.</summary>
   protected abstract string CommandLine { get; }

   protected override CommandOutcome Run(ScenarioRepository repository) =>
      new(repository, CommandLine, checksTheRepositoryAfterTheCommand: GetType().IsDefined(typeof(ChecksTheRepositoryAfterTheCommandAttribute), inherit: false));

   /// <summary>The text of the file at <paramref name="path"/> after the command, with its lines ending in <c>\n</c>.</summary>
   protected string TextOf(string path) => Outcome.Repository.TextOf(path);

   protected static string Lines(params string[] lines) => ScriptRun.Lines(lines);
}
