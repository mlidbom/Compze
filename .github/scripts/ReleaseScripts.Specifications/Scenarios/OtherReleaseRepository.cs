using System.Text;
using System.Text.Json;

namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// The repository of one of Compze's release repositories other than Compze's own (DevScripts' <c>Get-CompzeReleaseRepositories</c>),<br/>
/// such as Compze.Utilities or Compze.DbPool, as the scenario's <see cref="GitHubStandIn"/> serves it: git clones it from there, and the<br/>
/// scenario attaches assets to its releases there. Each such repository tags its releases by a scheme of its own, so the scenario<br/>
/// names each release's tag.
/// </summary>
public sealed class OtherReleaseRepository : ReleaseRepository
{
   readonly GitHubStandIn _gitHub;

   internal OtherReleaseRepository(string name, PublicFeedsStandIn publicFeeds, GitHubStandIn gitHub, string packingFolder)
      : this(new Uri($"https://github.com/mlidbom/{name}"), publicFeeds, gitHub, packingFolder) {}

   OtherReleaseRepository(Uri url, PublicFeedsStandIn publicFeeds, GitHubStandIn gitHub, string packingFolder) : base(gitHub.RepositoryFolder(url), url, publicFeeds, packingFolder)
   {
      _gitHub = gitHub;
      WriteFile("README.md", $"# {url}");
      Commit("The repository");
   }

   /// <summary>Releases the packages at the commit checked out: publishes each at its version, then tags the commit <paramref name="tag"/>.</summary>
   public void Release(string tag, params ScenarioPackage[] packages)
   {
      Publish(packages);
      Git("tag", tag);
   }

   /// <summary>
   /// Records, as an asset of the release <paramref name="tag"/>, the versions its binding check checked, as Compze.Utilities' releases do:<br/>
   /// <c>binding-checked-versions.json</c>, with <paramref name="thisRelease"/>, each package of the release with its version, and<br/>
   /// <paramref name="published"/>, each other Compze package checked beside them with the version checked.
   /// </summary>
   public void RecordTheVersionsTheBindingCheckChecked(string tag, IReadOnlyDictionary<string, string> thisRelease, IReadOnlyDictionary<string, string> published) =>
      _gitHub.AttachToTheRelease(Url, tag, "binding-checked-versions.json", Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { thisRelease, published })));
}
