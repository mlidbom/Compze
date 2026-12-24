using Compze.Must;
using Compze.xUnitBDD;

namespace DevScripts.Specifications.C_Export_ProjectsWithHistory;

/// <summary>
/// Compze.Library references Compze.Core, and Compze.Library.Specifications references Compze.Library and Compze.Tests.Common, which<br/>
/// isn't packable. C-Export-ProjectsWithHistory is to move Compze.Library and its specifications to a new repository, and is given no<br/>
/// version of any package.
/// </summary>
public class When_the_version_of_a_package_the_moved_library_needs_is_not_given : DevScriptsCommandSpecification
{
   const string Destination = "Destination";

   public When_the_version_of_a_package_the_moved_library_needs_is_not_given() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core");
      var library = repository.AddLibrary("Compze.Library");
      var common = repository.AddSpecifications("Compze.Tests.Common");
      var specifications = repository.AddSpecifications("Compze.Library.Specifications");
      library.References(core);
      specifications.References(library);
      specifications.References(common);
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => $"C-Export-ProjectsWithHistory -Project Compze.Library, Compze.Library.Specifications -Destination ./{Destination}";

   [XF] public void it_rejects_the_command_naming_the_library_that_stays_and_the_one_that_references_it_alone() =>
      Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("won't hold: Compze.Core, referenced by Compze.Library.", StringComparison.Ordinal)
                                                      && !it.PrintedText.Contains("Compze.Tests.Common", StringComparison.Ordinal));

   [XF] public void it_makes_no_destination_repository() => Outcome.Repository.Folders.Must().Satisfy(it => !it.Contains(Destination));

   [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
}
