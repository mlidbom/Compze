using System.Text.RegularExpressions;
using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A git repository a scenario builds that releases packages, standing in for Compze's: <see cref="ScenarioRepository"/>. Its packages<br/>
/// are laid out as Compze's are, each under <c>src</c> with its project file, its changelog and its code, all at the one <see cref="Version"/><br/>
/// that <see cref="CompzeVersionFile"/> sets, unless a package's project file states a version of its own, as before one version.
/// </summary>
public abstract partial class ReleaseRepository : ScenarioGitRepository
{
   /// <summary>The file that sets Compze's one version, from the repository's root.</summary>
   protected const string CompzeVersionFile = "CompzeVersion.props";

   readonly Dictionary<string, ScenarioPackage> _packages = [];

   private protected ReleaseRepository(string root, params string[] excluded) : base(root, excluded) {}

   /// <summary>The packages under <c>src</c>.</summary>
   public IReadOnlyCollection<ScenarioPackage> Packages => _packages.Values;

   /// <summary>Compze's one version, which <see cref="CompzeVersionFile"/> sets.</summary>
   public string Version => VersionElement().Match(ReadFile(CompzeVersionFile)).Groups[1].Value;

   /// <summary>Sets Compze's one version.</summary>
   public void SetVersion(string version) =>
      WriteFile(CompzeVersionFile, "<Project>", "  <PropertyGroup>", $"    <Version>{version}</Version>", "  </PropertyGroup>", "</Project>");

   /// <summary>
   /// Adds a package under <c>src</c> at Compze's one <see cref="Version"/>, with a changelog whose sections are an empty<br/>
   /// <c>## Unreleased</c>, and that version's.
   /// </summary>
   public ScenarioPackage AddPackage(string id) => Add(new ScenarioPackage(this, id, versionOfItsOwn: null));

   /// <summary>
   /// Adds a package under <c>src</c> whose project file states <paramref name="version"/>, as every package's did before Compze's one<br/>
   /// version, with a changelog whose one section is that version's.
   /// </summary>
   public ScenarioPackage AddPackageWithAVersionOfItsOwn(string id, string version = "1.0.0") => Add(new ScenarioPackage(this, id, version));

   ScenarioPackage Add(ScenarioPackage package)
   {
      _packages.Add(package.Id, package);
      return package;
   }

   /// <summary>A release is of what is committed: a scenario that releases a package it hasn't committed is a scenario's mistake.</summary>
   private protected void AssertIsCommitted(ScenarioPackage package)
   {
      if(Git("status", "--porcelain", "--", package.ProjectFolder).Output.Count > 0)
         throw new InvalidOperationException($"The scenario releases {package.Id} with changes it hasn't committed. Commit them first.");
   }

   [GeneratedRegex("<Version>([^<]+)</Version>")] private static partial Regex VersionElement();
}
