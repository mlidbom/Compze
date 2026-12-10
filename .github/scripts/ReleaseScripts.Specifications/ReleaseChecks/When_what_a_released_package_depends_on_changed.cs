// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// A released package's shipped dependencies, what its nuspec says it depends on, changed since its release while its own files<br/>
/// didn't: the release would leave it at its released version, whose consumers restore the dependencies it was released with.
/// </summary>
public abstract class When_what_a_released_package_depends_on_changed : ReleaseChecksSpecification
{
   /// <summary>
   /// Compze.Library 1.0.0 is released depending on the package Compze.DbPool at <c>$(CompzeDbPoolVersion)</c>, which a build-wide file<br/>
   /// sets to 1.0.0, as Compze.Sql.Testing was.
   /// </summary>
   public class and_a_build_wide_file_raised_the_version_of_a_package_it_depends_on : When_what_a_released_package_depends_on_changed
   {
      public and_a_build_wide_file_raised_the_version_of_a_package_it_depends_on() => Given(repository =>
      {
         repository.SetBuildWideProperty("CompzeDbPoolVersion", "1.0.0");
         var library = repository.AddPackage(LibraryId);
         library.ReferencePackage("Compze.DbPool", "$(CompzeDbPoolVersion)");
         repository.Commit("Add the library");
         repository.Release(library);
         repository.SetBuildWideProperty("CompzeDbPoolVersion", "1.1.0");
         repository.Commit("Take Compze.DbPool 1.1.0");
      });

      [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

      [XF] public void the_refusal_names_the_package_and_its_changed_dependency() =>
         Printed.Must().Contain(Lines("  Compze.Library 1.0.0, released as Compze.Library/v1.0.0:",
                                      "    dependencies changed since the release:",
                                      "      dependency on Compze.DbPool for net11.0: 1.1.0, was 1.0.0"));
   }

   /// <summary>The package Compze.Analyzers, which Compze.Library 1.0.0 was released referencing with all its assets private, is raised.</summary>
   public class and_a_build_wide_file_raised_the_version_of_a_package_it_keeps_private : When_what_a_released_package_depends_on_changed
   {
      public and_a_build_wide_file_raised_the_version_of_a_package_it_keeps_private() => Given(repository =>
      {
         repository.SetBuildWideProperty("CompzeAnalyzersVersion", "1.0.0");
         var library = repository.AddPackage(LibraryId);
         library.ReferencePackagePrivately("Compze.Analyzers", "$(CompzeAnalyzersVersion)");
         repository.Commit("Add the library");
         repository.Release(library);
         repository.SetBuildWideProperty("CompzeAnalyzersVersion", "1.1.0");
         repository.Commit("Take Compze.Analyzers 1.1.0");
      });

      [XF] public void the_checks_pass_with_nothing_to_release() =>
         new { Outcome.Run.ExitCode, Printed }.Must().Satisfy(it => it.ExitCode == 0 && it.Printed.Contains("No new packages to release.", StringComparison.Ordinal));
   }

   /// <summary>
   /// Compze.Library 1.0.0 is released referencing, with all its assets private, a project of its own that is no package and states no<br/>
   /// version, as Compze.Teventive references its analyzers' project. Then a file outside every package changes.
   /// </summary>
   public class and_it_references_privately_a_project_that_is_no_package : When_what_a_released_package_depends_on_changed
   {
      public and_it_references_privately_a_project_that_is_no_package() => Given(repository =>
      {
         var library = repository.AddPackage(LibraryId);
         library.ReferencePrivatelyAProjectThatIsNoPackage();
         repository.Commit("Add the library");
         repository.Release(library);
         repository.WriteFile("README.md", "# The repository");
         repository.Commit("Add the readme");
      });

      [XF] public void the_checks_pass_with_nothing_to_release() =>
         new { Outcome.Run.ExitCode, Printed }.Must().Satisfy(it => it.ExitCode == 0 && it.Printed.Contains("No new packages to release.", StringComparison.Ordinal));
   }

   /// <summary>
   /// Compze.Library 1.0.0 and Compze.Application 1.0.0, which references Compze.Library's project, are released, and then Compze.Library<br/>
   /// 1.1.0: Compze.Application's project reference now gives it 1.1.0, which a release of Compze.Library alone makes no change to it.
   /// </summary>
   public class and_a_package_it_references_as_a_project_was_released_since : When_what_a_released_package_depends_on_changed
   {
      protected ScenarioPackage Library { get; private set; } = null!;
      protected ScenarioPackage Application { get; private set; } = null!;

      public and_a_package_it_references_as_a_project_was_released_since() => Given(repository =>
      {
         Library = repository.AddPackage(LibraryId);
         Application = repository.AddPackage(ApplicationId);
         Application.ReferenceProjectOf(Library);
         repository.Commit("Add the library and the application");
         repository.Release(Library, Application);
         Library.ChangeCode();
         Library.SetVersion("1.1.0");
         Library.AddChangelogSection("1.1.0", "- Changes the library.");
         repository.Commit("Release the library's change");
         repository.Release(Library);
      });

      [XF] public void the_checks_pass_with_nothing_to_release() =>
         new { Outcome.Run.ExitCode, Printed }.Must().Satisfy(it => it.ExitCode == 0 && it.Printed.Contains("No new packages to release.", StringComparison.Ordinal));

      /// <summary>
      /// Compze.Library leaves the repository, as Compze.Threading did, and Compze.Application references it as a package at<br/>
      /// <c>$(CompzeLibraryVersion)</c>, which a build-wide file sets to 1.1.0, the version Compze.Library had as it left. Its project<br/>
      /// file's change is acknowledged.
      /// </summary>
      public class and_then_left_the_repository_for_a_package_at_the_version_it_left_with : and_a_package_it_references_as_a_project_was_released_since
      {
         public and_then_left_the_repository_for_a_package_at_the_version_it_left_with() => Given(repository =>
         {
            repository.Remove(Library);
            repository.SetBuildWideProperty("CompzeLibraryVersion", "1.1.0");
            Application.StopReferencing(LibraryId);
            Application.ReferencePackage(LibraryId, "$(CompzeLibraryVersion)");
            repository.Commit("Take Compze.Library as a package from its own repository");
            repository.AcknowledgeUnreleasedChanges(Application, "References Compze.Library as a package, at the version it left with.");
            repository.Commit("Acknowledge the application's changes");
         });

         [XF] public void the_checks_pass_with_nothing_to_release_comparing_the_package_with_the_version_the_project_left_with() =>
            new { Outcome.Run.ExitCode, Printed }.Must().Satisfy(it => it.ExitCode == 0 && it.Printed.Contains("No new packages to release.", StringComparison.Ordinal));

         public class and_its_version_was_raised_since : and_then_left_the_repository_for_a_package_at_the_version_it_left_with
         {
            public and_its_version_was_raised_since() => Given(repository =>
            {
               repository.SetBuildWideProperty("CompzeLibraryVersion", "1.2.0");
               repository.Commit("Take Compze.Library 1.2.0");
            });

            [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

            [XF] public void the_refusal_names_the_dependency_with_the_version_the_project_left_with() =>
               Printed.Must().Contain(Lines("  Compze.Application 1.0.0, released as Compze.Application/v1.0.0:",
                                            "    dependencies changed since the release:",
                                            "      dependency on Compze.Library for net11.0: 1.2.0, was 1.1.0"));
         }
      }
   }
}
