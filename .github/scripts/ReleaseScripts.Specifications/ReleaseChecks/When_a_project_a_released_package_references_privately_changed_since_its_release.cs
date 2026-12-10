// ReSharper disable InconsistentNaming
using Compze.Must;
using Compze.xUnitBDD;
using ReleaseScripts.Specifications.Scenarios;

#pragma warning disable CA1052 // BDD-style nested specification classes cannot be static

namespace ReleaseScripts.Specifications.ReleaseChecks;

/// <summary>
/// Compze.Library 1.0.0 is released referencing, with all its assets private, a project of its own that is no package, as Compze.Teventive<br/>
/// references its analyzers' project to pack them into its package. Such a project is no dependency of the package: what it builds is in<br/>
/// the package itself, so the package ships that project's files as it ships its own.
/// </summary>
public class When_a_project_a_released_package_references_privately_changed_since_its_release : ReleaseChecksSpecification
{
   public When_a_project_a_released_package_references_privately_changed_since_its_release() => Given(repository =>
   {
      var library = repository.AddPackage(LibraryId);
      library.ReferencePrivatelyAProjectThatIsNoPackage();
      repository.Commit("Add the library");
      repository.Release(library);
      library.ChangeTheCodeOfTheProjectItReferencesPrivately();
      repository.Commit("Change the code of the library's analyzers");
   });

   [XF] public void the_checks_exit_with_1_refusing_the_release() => Outcome.Run.ExitCode.Must().Be(1);

   [XF] public void the_refusal_names_the_package_and_the_changed_file_of_the_project_it_references_privately() =>
      Printed.Must().Contain(Lines("  Compze.Library 1.0.0, released as Compze.Library/v1.0.0:",
                                   "    files changed since the release:",
                                   "      src/Compze.Library.Analyzers/Code.cs",
                                   "For each package, either:"));
}
