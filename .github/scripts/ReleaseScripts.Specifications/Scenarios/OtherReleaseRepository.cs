namespace ReleaseScripts.Specifications.Scenarios;

/// <summary>
/// The repository of one of Compze's release repositories other than Compze's own, such as Compze.Utilities or Compze.DbPool, as the<br/>
/// scenario's <see cref="GitHubStandIn"/> serves it: git clones it from there, and the scripts read its files there. Each such repository<br/>
/// tags its releases by a scheme of its own, so the scenario names each release's tag.
/// </summary>
public sealed class OtherReleaseRepository : ReleaseRepository
{
   internal OtherReleaseRepository(string name, PublicFeedsStandIn publicFeeds, GitHubStandIn gitHub, string packingFolder)
      : this(new Uri($"https://github.com/mlidbom/{name}"), publicFeeds, gitHub, packingFolder) {}

   OtherReleaseRepository(Uri url, PublicFeedsStandIn publicFeeds, GitHubStandIn gitHub, string packingFolder) : base(gitHub.RepositoryFolder(url), url, publicFeeds, packingFolder)
   {
      WriteFile("README.md", $"# {url}");
      Commit("The repository");
   }

   /// <summary>Releases the packages at the commit checked out: publishes each at its version, then tags the commit <paramref name="tag"/>.</summary>
   public void Release(string tag, params ScenarioPackage[] packages)
   {
      Publish(packages);
      Git("tag", tag);
   }
}
