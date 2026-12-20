using Compze.Must;
using Compze.xUnitBDD;

namespace DevScripts.Specifications.C_FlexRef_Sync;

/// <summary>The repository has no <c>FlexRef.config.xml</c>, so FlexRef rejects the sync request from <c>C-FlexRef-Sync</c>.</summary>
public class When_FlexRef_s_configuration_is_missing : DevScriptsCommandSpecification
{
   public When_FlexRef_s_configuration_is_missing() => Given(repository =>
   {
      repository.AddLibrary("Compze.Library");
      File.Delete(Path.Combine(repository.Root, "FlexRef.config.xml"));
      repository.Commit("The library, and no FlexRef configuration");
   });

   protected override string CommandLine => "C-FlexRef-Sync";

   [XF] public void it_fails_with_what_FlexRef_wrote_about_why() =>
      Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("FlexRef.config.xml not found", StringComparison.Ordinal)
                                                      && it.PrintedText.Contains("dotnet flexref sync failed with exit code 1", StringComparison.Ordinal));

   /// <summary>C-Create-Project, which ends by syncing FlexRef, creates Compze.Library.Testing.</summary>
   public class and_a_project_command_syncs_it : When_FlexRef_s_configuration_is_missing
   {
      protected override string CommandLine => "C-Create-Project -ProjectName Compze.Library.Testing";

      [XF] public void the_command_fails_saying_the_sync_failed() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("dotnet flexref sync failed with exit code 1", StringComparison.Ordinal));
   }
}
