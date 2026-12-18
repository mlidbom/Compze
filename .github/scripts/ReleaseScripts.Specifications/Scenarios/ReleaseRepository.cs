using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A git repository a scenario builds that releases packages, standing in for Compze's: <see cref="ScenarioRepository"/>. Its packages<br/>
/// are laid out as Compze's are, each under <c>src</c> with its project file, which states its version, its changelog and its code.
/// </summary>
public abstract class ReleaseRepository : ScenarioGitRepository
{
   readonly Dictionary<string, ScenarioPackage> _packages = [];

   private protected ReleaseRepository(string root, params string[] excluded) : base(root, excluded) {}

   /// <summary>The packages under <c>src</c>.</summary>
   public IReadOnlyCollection<ScenarioPackage> Packages => _packages.Values;

   /// <summary>Adds a package under <c>src</c>, at <paramref name="version"/>, with a changelog whose one section is that version's.</summary>
   public ScenarioPackage AddPackage(string id, string version = "1.0.0")
   {
      var package = new ScenarioPackage(this, id, version);
      _packages.Add(id, package);
      return package;
   }

   /// <summary>A release is of what is committed: a scenario that releases a package it hasn't committed is a scenario's mistake.</summary>
   private protected void AssertIsCommitted(ScenarioPackage package)
   {
      if(Git("status", "--porcelain", "--", package.ProjectFolder).Output.Count > 0)
         throw new InvalidOperationException($"The scenario releases {package.Id} with changes it hasn't committed. Commit them first.");
   }
}
