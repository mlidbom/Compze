using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A repository that uses Compze's packages, as Deskmancer and JAStudio do: a git repository with the projects<br/>
/// <see cref="AddProject"/> adds, where a scenario runs a command such as <c>C-Find-ConsumersTheReleaseMayBreak</c>.
/// </summary>
public sealed class ConsumerRepository : ScenarioGitRepository
{
   internal ConsumerRepository(string root) : base(root) {}

   /// <summary>Adds a project at <paramref name="path"/>, such as <c>App/App.csproj</c>, to the repository.</summary>
   public ConsumerProject AddProject(string path) => new(this, path);
}
