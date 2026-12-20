using Compze.Must;
using Compze.xUnitBDD;

namespace DevScripts.Specifications.C_Build;

/// <summary>Building a fresh checkout before an hsession has attached the shared Claude rules and skills.</summary>
public class When_the_checkout_has_no_shared_catalog : DevScriptsCommandSpecification
{
   public When_the_checkout_has_no_shared_catalog() => Given(repository =>
   {
      repository.AddLibrary("Compze.Library");
      repository.WriteFile("src/TestUsingPluggableComponentCombinations.example", "MySql:Microsoft:Tcp");
      repository.Commit("A library to build");
   });

   protected override string CommandLine => "C-Build";

   [XF] public void it_warns_about_the_missing_catalog() => Outcome.Run.PrintedText.Must().Contain("no .claude-shared");

   [XF] public void it_builds_the_library() =>
      Outcome.Run.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("C-Build compiled 1 of 1", StringComparison.Ordinal));

   /// <summary>The explicit verification requires the targets of the links too.</summary>
   public class and_the_developer_requests_link_verification : When_the_checkout_has_no_shared_catalog
   {
      protected override string CommandLine => "C-Verify-ClaudeConfigSymlinks";

      [XF] public void verification_fails() => Outcome.Run.ExitCode.Must().Be(1);
   }

   /// <summary>Git checked out a symlink as the text of its target.</summary>
   public class and_a_symlink_is_a_plain_file : When_the_checkout_has_no_shared_catalog
   {
      public and_a_symlink_is_a_plain_file() =>
         Given(it => it.CommitSymlinkCheckedOutAsPlainText(".claude/rules/shared", "../../.claude-shared/rules"));

      [XF] public void it_rejects_the_build_and_identifies_the_link() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains(".claude/rules/shared as a symlink", StringComparison.Ordinal));
   }
}
