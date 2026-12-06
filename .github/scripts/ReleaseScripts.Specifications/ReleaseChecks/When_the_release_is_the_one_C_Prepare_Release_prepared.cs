// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Compze.Library 1.0.0 and Compze.Application 1.0.0, which uses Compze.Library's internals, are released. Then Compze.Library's code<br/>
/// changes and its changelog gains an entry, and C-Prepare-Release prepares the release, whose changes are committed: Compze.Library<br/>
/// 1.1.0, and Compze.Application 1.0.1, whose changelog section names the exact version of Compze.Library it now requires. What the<br/>
/// preparation writes is what the checks require.
/// </summary>
public class When_the_release_is_the_one_C_Prepare_Release_prepared : ReleaseChecksSpecification
{
   public When_the_release_is_the_one_C_Prepare_Release_prepared() => Given(repository =>
   {
      var library = repository.AddPackage(LibraryId);
      var application = repository.AddPackage(ApplicationId);
      application.ReferenceProjectOf(library);
      library.GrantInternalsVisibleTo(application);
      repository.Commit("Add the library and the application, which uses its internals");
      repository.Release(library, application);
      library.ChangeCode();
      library.AddChangelogEntry("- Adds a greeting.");
      repository.Commit("Add a greeting to the library");
      repository.PrepareTheRelease();
      repository.Commit("Prepare the release");
   });

   [XF] public void the_checks_exit_with_0_passing_the_release() => Outcome.Run.ExitCode.Must().Be(0);

   [XF] public void both_prepared_versions_are_staged_for_publishing() => Outcome.StagedPackages.Must().SequenceEqual(["Compze.Application 1.0.1", "Compze.Library 1.1.0"]);
}
