using Compze.Must;
using Compze.xUnitBDD;

namespace ReleaseScripts.Specifications.CompzePackagesUpgrade;

/// <summary>
/// Compze.DbPool's repository released its packages Compze.DbPool and Compze.DbPool.ServiceClient 1.0.0, then 1.1.0, and keeps their changes<br/>
/// in one CHANGELOG.md at its root, as Keep a Changelog lays one out, beside each package's own changelog under <c>src</c>, which<br/>
/// holds its history from before it moved there. The consumer names both at 1.0.0.
/// </summary>
public class When_a_package_family_keeps_one_changelog_for_its_packages : CompzePackagesUpgradeSpecification
{
   public When_a_package_family_keeps_one_changelog_for_its_packages() => Given(repository =>
   {
      var dbPoolRepository = repository.AddOtherReleaseRepository("Compze.DbPool");
      var dbPool = dbPoolRepository.AddPackage("Compze.DbPool");
      var serviceClient = dbPoolRepository.AddPackage("Compze.DbPool.ServiceClient");
      dbPoolRepository.WriteFile("CHANGELOG.md", "# Changelog", "", "## [Unreleased]", "", "## [1.0.0] - 2026-12-01", "", "- The first release.");
      dbPoolRepository.Commit("Add the family");
      dbPoolRepository.Release("v1.0.0", dbPool, serviceClient);
      dbPool.SetVersion("1.1.0");
      serviceClient.SetVersion("1.1.0");
      dbPoolRepository.WriteFile("CHANGELOG.md", "# Changelog", "", "## [Unreleased]", "", "## [1.1.0] - 2026-12-11", "", "- Faster leases.", "", "## [1.0.0] - 2026-12-01", "", "- The first release.");
      dbPoolRepository.Commit("Release 1.1.0");
      dbPoolRepository.Release("v1.1.0", dbPool, serviceClient);

      Consumer.WritePackagesProps("", withTransitivePinning: true, ("Compze.DbPool", "1.0.0"), ("Compze.DbPool.ServiceClient", "1.0.0"));
      var app = Consumer.AddProject("App/App.csproj");
      app.ReferencePackage("Compze.DbPool");
      app.ReferencePackage("Compze.DbPool.ServiceClient");
   });

   [XF] public void it_succeeds() => Outcome.Run.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void it_prints_the_family_s_changelog_section_once_for_both_packages() =>
      Printed.Must().Contain(Lines("== Compze.DbPool, Compze.DbPool.ServiceClient 1.0.0 -> 1.1.0 ==",
                                   "",
                                   "## 1.1.0",
                                   "",
                                   "- Faster leases."));
}
