using Compze.Must;
using Compze.xUnitBDD;

namespace DevScripts.Specifications.C_Build;

public class When_a_repository_with_one_library_is_built : DevScriptsCommandSpecification
{
   public When_a_repository_with_one_library_is_built() => Given(repository =>
   {
      repository.AddLibrary("Compze.Library");
      repository.WriteFile("src/TestUsingPluggableComponentCombinations.example", "MySql:Microsoft:Tcp");
      repository.Commit("A library to build");
   });

   protected override string CommandLine => "C-Build";

   [XF] public void it_builds_the_library() =>
      Outcome.Run.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("C-Build compiled 1 of 1", StringComparison.Ordinal));
}
