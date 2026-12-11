using ScriptScenarios;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// A git repository a scenario builds that releases packages, standing in for one of Compze's release repositories: Compze's own,<br/>
/// <see cref="ScenarioRepository"/>, or another, <see cref="OtherReleaseRepository"/>. Its packages are laid out as Compze's are, each<br/>
/// under <c>src</c> with its project file, which states its version, its changelog and its code. What the scenario publishes of it goes<br/>
/// to the scenario's <see cref="PublicFeedsStandIn"/>, packed as the repository at <see cref="Url"/> packs its packages.
/// </summary>
public abstract class ReleaseRepository : ScenarioGitRepository
{
   static readonly TimeSpan PackTimeout = TimeSpan.FromMinutes(1);
   static readonly string PackScript = Path.Combine(AppContext.BaseDirectory, "ScenarioHarness", "Pack-ScenarioPackages.ps1");

   readonly Dictionary<string, ScenarioPackage> _packages = [];

   /// <summary>Where it packs what it publishes, before publishing it: a folder of the scenario's, outside every repository.</summary>
   readonly string _packingFolder;

   private protected ReleaseRepository(string root, Uri url, PublicFeedsStandIn publicFeeds, string packingFolder, params string[] excluded) : base(root, excluded)
   {
      Url = url;
      PublicFeeds = publicFeeds;
      _packingFolder = packingFolder;
   }

   /// <summary>The repository on GitHub, as the manifests of its packages name it.</summary>
   public Uri Url { get; }

   private protected PublicFeedsStandIn PublicFeeds { get; }

   /// <summary>The packages under <c>src</c>.</summary>
   public IReadOnlyCollection<ScenarioPackage> Packages => _packages.Values;

   /// <summary>Adds a package under <c>src</c>, at <paramref name="version"/>, with a changelog whose one section is that version's.</summary>
   public ScenarioPackage AddPackage(string id, string version = "1.0.0")
   {
      var package = new ScenarioPackage(this, id, version);
      _packages.Add(id, package);
      return package;
   }

   /// <summary>Removes the package's folder: the package leaves the repository, as Compze's DbPool and Threading did.</summary>
   public void Remove(ScenarioPackage package)
   {
      Directory.Delete(Path.Combine(Root, package.ProjectFolder), recursive: true);
      _packages.Remove(package.Id);
   }

   /// <summary>Publishes each package at its version, packed from the commit checked out, to the public feeds, and tags nothing.</summary>
   public void Publish(params ScenarioPackage[] packages)
   {
      foreach(var package in packages) AssertIsCommitted(package);
      var packed = Path.Combine(_packingFolder, $"packed-{Guid.NewGuid():N}");
      ProgramRun.Of("pwsh", ["-NoProfile", "-NonInteractive", "-File", PackScript, "-RepositoryRoot", Root, "-OutputDirectory", packed, "-PackageId", string.Join(',', packages.Select(package => package.Id)), "-RepositoryUrl", Url.AbsoluteUri],
                    Root, PackTimeout)
                .Succeeded($"Packing {string.Join(", ", packages.Select(package => package.Id))}");
      foreach(var package in packages) PublicFeeds.Publish(package.Id, package.Version, File.ReadAllBytes(Path.Combine(packed, $"{package.Id}.{package.Version}.nupkg")));
      Directory.Delete(packed, recursive: true);
   }

   /// <summary>A release is of what is committed: a scenario that releases a package it hasn't committed is a scenario's mistake.</summary>
   private protected void AssertIsCommitted(ScenarioPackage package)
   {
      if(Git("status", "--porcelain", "--", package.ProjectFolder).Output.Count > 0)
         throw new InvalidOperationException($"The scenario releases {package.Id} with changes it hasn't committed. Commit them first.");
   }
}
