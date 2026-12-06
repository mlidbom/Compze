// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Compze.Library 1.0.0 is released, and its version is still 1.0.0, so the release would leave it at its released version:<br/>
/// the release checks refuse when what it ships changed since, unless the changes are acknowledged as shipping nothing a consumer sees.
/// </summary>
public abstract class When_a_released_package_changed_since_its_release : ReleaseChecksSpecification
{
   protected ScenarioPackage Library { get; private set; } = null!;

   protected When_a_released_package_changed_since_its_release() => Given(repository =>
   {
      Library = repository.AddPackage(LibraryId);
      repository.Commit("Add the library");
      repository.Release(Library);
   });

   public class and_its_code_changed : When_a_released_package_changed_since_its_release
   {
      public and_its_code_changed() => Given(repository =>
      {
         Library.ChangeCode();
         repository.Commit("Change the library's code");
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_names_the_package_its_release_tag_and_the_changed_file() =>
         Printed.Must().Contain(Lines("What these packages ship changed since their release, and the release would leave them at their released version:",
                                      "  Compze.Library 1.0.0, released as Compze.Library/v1.0.0:",
                                      "    files changed since the release:",
                                      "      src/Compze.Library/Code.cs",
                                      "For each package, either:"));

      [XF] public void nothing_is_staged_for_publishing() => Outcome.StagedPackages.Must().BeEmpty();
   }

   public class and_its_code_changed_and_the_changes_are_acknowledged : When_a_released_package_changed_since_its_release
   {
      public and_its_code_changed_and_the_changes_are_acknowledged() => Given(repository =>
      {
         Library.ChangeCode();
         repository.Commit("Change the library's code");
         repository.AcknowledgeUnreleasedChanges(Library, "Comments only.");
         repository.Commit("Acknowledge the library's changes");
      });

      [XF] public void the_checks_pass_with_nothing_to_release() =>
         new { Outcome.Run.ExitCode, Printed }.Must().Satisfy(it => it.ExitCode == 0 && it.Printed.Contains("No new packages to release.", StringComparison.Ordinal));

      public class and_its_code_changed_again_since : and_its_code_changed_and_the_changes_are_acknowledged
      {
         public and_its_code_changed_again_since() => Given(repository =>
         {
            repository.WriteFile($"{Library.ProjectFolder}/MoreCode.cs", "public static class MoreCode { }");
            repository.Commit("Change the library's code again");
         });

         [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

         [XF] public void the_refusal_names_only_the_file_changed_since_the_acknowledged_commit() =>
            Printed.Must().Satisfy(it => it.Contains("      src/Compze.Library/MoreCode.cs", StringComparison.Ordinal)
                                      && !it.Contains("      src/Compze.Library/Code.cs", StringComparison.Ordinal)
                                      && it.Contains(", up to which its changes are acknowledged:", StringComparison.Ordinal));
      }
   }

   public class and_only_its_changelog_and_documentation_changed : When_a_released_package_changed_since_its_release
   {
      public and_only_its_changelog_and_documentation_changed() => Given(repository =>
      {
         Library.AddChangelogEntry("- Documents the library.");
         Library.ChangeDocumentation();
         repository.Commit("Document the library");
      });

      [XF] public void the_checks_pass_with_nothing_to_release() =>
         new { Outcome.Run.ExitCode, Printed }.Must().Satisfy(it => it.ExitCode == 0 && it.Printed.Contains("No new packages to release.", StringComparison.Ordinal));
   }
}
