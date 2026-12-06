// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Compze.Library 1.0.0 and Compze.Application 1.0.0, which references Compze.Library's project, are released, and then Compze.Library<br/>
/// 1.1.0. Compze.Application changes, and its version becomes 1.1.0, which requires Compze.Library 1.1.0 or newer where 1.0.0 required<br/>
/// 1.0.0 or newer: a minor version up, so upgrading to it upgrades Compze.Library across changes a consumer may meet.
/// </summary>
public abstract class When_a_version_raises_a_dependency_floor_across_a_minor_version : ReleaseChecksSpecification
{
   const string RaisedFloorsLine = "- **Requires newer minor versions of other Compze packages:** Compze.Library 1.1.0 (was 1.0.0). Upgrading to this version upgrades each package listed here too, so their changelogs apply to this upgrade as well.";

   protected ScenarioPackage Application { get; private set; } = null!;

   protected When_a_version_raises_a_dependency_floor_across_a_minor_version() => Given(repository =>
   {
      var library = repository.AddPackage(LibraryId);
      Application = repository.AddPackage(ApplicationId);
      Application.ReferenceProjectOf(library);
      repository.Commit("Add the library and the application");
      repository.Release(library, Application);
      library.ChangeCode();
      library.SetVersion("1.1.0");
      library.AddChangelogSection("1.1.0", "- Changes the library.");
      repository.Commit("Release the library's change");
      repository.Release(library);
      Application.ChangeCode();
      Application.SetVersion("1.1.0");
   });

   public class and_its_changelog_section_does_not_say_so : When_a_version_raises_a_dependency_floor_across_a_minor_version
   {
      public and_its_changelog_section_does_not_say_so() => Given(repository =>
      {
         Application.AddChangelogSection("1.1.0", "- Changes the application.");
         repository.Commit("Prepare the application's release");
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_gives_the_line_to_add_to_the_section() =>
         Printed.Must().Contain(Lines("  - the 1.1.0 section of src/Compze.Application/CHANGELOG.md doesn't state which Compze packages the version requires newer minor versions of than 1.0.0 did. Add this line to it:",
                                      $"      {RaisedFloorsLine}"));
   }

   public class and_its_changelog_section_says_so : When_a_version_raises_a_dependency_floor_across_a_minor_version
   {
      public and_its_changelog_section_says_so() => Given(repository =>
      {
         Application.AddChangelogSection("1.1.0", "- Changes the application.", RaisedFloorsLine);
         repository.Commit("Prepare the application's release");
      });

      [XF] public void the_checks_exit_with_0_passing_the_release() => Outcome.Run.ExitCode.Must().Be(0);

      [XF] public void the_version_is_staged_for_publishing() => Outcome.StagedPackages.Must().SequenceEqual(["Compze.Application 1.1.0"]);
   }
}
