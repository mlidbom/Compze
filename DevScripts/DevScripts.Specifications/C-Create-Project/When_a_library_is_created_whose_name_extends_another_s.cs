using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Create_Project;

/// <summary>
/// Compze.Library and Compze.Other are each in a solution folder of their own in Compze.AllProjects.slnx, and each in a solution of<br/>
/// its own, Compze.Library.slnx and Compze.Other.slnx. FlexRef is synced. C-Create-Project creates Compze.Library.Testing, whose<br/>
/// neighbour, the sproj whose name shares the most leading parts with its name, is Compze.Library.
/// </summary>
[ChecksTheRepositoryAfterTheCommand]
public class When_a_library_is_created_whose_name_extends_another_s : DevScriptsCommandSpecification
{
   public When_a_library_is_created_whose_name_extends_another_s() => Given(repository =>
   {
      var library = repository.AddLibrary("Compze.Library", solutionFolder: "/Compze.Library/");
      var other = repository.AddLibrary("Compze.Other", solutionFolder: "/Compze.Other/");
      repository.AddSolution("Compze.Library.slnx", library);
      repository.AddSolution("Compze.Other.slnx", other);
      repository.SyncFlexRef();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Create-Project -ProjectName Compze.Library.Testing";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void its_project_file_is_in_a_folder_of_its_own_under_src() => Outcome.Repository.Files.Must().Contain("src/Compze.Library.Testing/Compze.Library.Testing.csproj");

   [XF] public void Compze_AllProjects_slnx_lists_it_on_the_line_after_its_neighbour_in_its_neighbour_s_solution_folder() =>
      TextOf(ScenarioRepository.AllProjectsSolution).Must().Be(Lines("<Solution>",
                                                                     """  <Folder Name="/Compze.Library/">""",
                                                                     """    <Project Path="src/Compze.Library/Compze.Library.csproj" />""",
                                                                     """    <Project Path="src/Compze.Library.Testing/Compze.Library.Testing.csproj" />""",
                                                                     "  </Folder>",
                                                                     """  <Folder Name="/Compze.Other/">""",
                                                                     """    <Project Path="src/Compze.Other/Compze.Other.csproj" />""",
                                                                     "  </Folder>",
                                                                     "</Solution>",
                                                                     ""));

   [XF] public void another_solution_that_holds_its_neighbour_lists_it_on_the_line_after_its_neighbour() =>
      TextOf("Compze.Library.slnx").Must().Be(Lines("<Solution>",
                                                    """  <Project Path="src/Compze.Library/Compze.Library.csproj" />""",
                                                    """  <Project Path="src/Compze.Library.Testing/Compze.Library.Testing.csproj" />""",
                                                    "</Solution>",
                                                    ""));

   [XF] public void a_solution_that_does_not_hold_its_neighbour_does_not_list_it() =>
      TextOf("Compze.Other.slnx").Must().Be(Lines("<Solution>", """  <Project Path="src/Compze.Other/Compze.Other.csproj" />""", "</Solution>", ""));

   [XF] public void Directory_Build_props_has_FlexRef_s_property_for_it() => TextOf("Directory.Build.props").Must().Contain("<UsePackageReference_Compze_Library_Testing ");

   [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_csproj_check_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_project_files_solutions_and_Directory_Build_props_have_LF_line_endings() =>
      Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Lf));

   [XF] public void no_project_file_solution_or_Directory_Build_props_begins_with_a_byte_order_mark() =>
      Outcome.Repository.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark().Must().BeEmpty();

   /// <summary>Every project file, solution and <c>Directory.Build.props</c> has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_files_have_CRLF_line_endings : When_a_library_is_created_whose_name_extends_another_s
   {
      public and_its_files_have_CRLF_line_endings() => Given(repository => repository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps());

      [XF] public void the_files_it_had_keep_their_CRLF_line_endings() =>
         Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps()
                .Must().Satisfy(it => it.Where(file => file.Key != "src/Compze.Library.Testing/Compze.Library.Testing.csproj").All(file => file.Value == LineEndings.Crlf));
   }

   /// <summary>Its name, Compze.Library.Specifications, ends as the names of specifications sprojs do.</summary>
   public class and_its_name_is_that_of_a_specifications_sproj : When_a_library_is_created_whose_name_extends_another_s
   {
      protected override string CommandLine => "C-Create-Project -ProjectName Compze.Library.Specifications";

      [XF] public void its_project_file_is_in_a_folder_of_its_own_under_test() => Outcome.Repository.Files.Must().Contain("test/Compze.Library.Specifications/Compze.Library.Specifications.csproj");

      [XF] public void Compze_AllProjects_slnx_lists_it_after_its_neighbour() =>
         TextOf(ScenarioRepository.AllProjectsSolution).Must().Contain(Lines("""    <Project Path="src/Compze.Library/Compze.Library.csproj" />""",
                                                                             """    <Project Path="test/Compze.Library.Specifications/Compze.Library.Specifications.csproj" />"""));
   }

   /// <summary>The repository has Compze.Tests.CodePolicies, whose code policies inspect the assemblies it loads.</summary>
   public class and_the_repository_has_the_code_policies_sproj : When_a_library_is_created_whose_name_extends_another_s
   {
      const string CodePoliciesProjectFile = "test/Compze.Tests.CodePolicies/Compze.Tests.CodePolicies.csproj";

      public and_the_repository_has_the_code_policies_sproj() => Given(repository =>
      {
         repository.AddSpecifications("Compze.Tests.CodePolicies");
         repository.Commit("The code policies' sproj");
      });

      [XF] public void Compze_Tests_CodePolicies_does_not_reference_a_library() => TextOf(CodePoliciesProjectFile).Must().NotContain("Compze.Library.Testing");

      [ChecksTheRepositoryAfterTheCommand]
      public class and_the_project_it_creates_is_a_specifications_sproj : and_the_repository_has_the_code_policies_sproj
      {
         protected override string CommandLine => "C-Create-Project -ProjectName Compze.Library.Specifications";

         [XF] public void Compze_Tests_CodePolicies_references_it() =>
            TextOf(CodePoliciesProjectFile).Must().Contain("""<ProjectReference Include="..\Compze.Library.Specifications\Compze.Library.Specifications.csproj" />""");

         [XF] public void the_solution_builds_with_the_reference() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

         [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change_after_it() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });
      }
   }

   /// <summary>Its name, Compze.Unrelated, shares only its first part, Compze, with the name of any other sproj.</summary>
   public class and_no_sproj_shares_more_than_the_first_part_of_its_name : When_a_library_is_created_whose_name_extends_another_s
   {
      protected override string CommandLine => "C-Create-Project -ProjectName Compze.Unrelated";

      [XF] public void it_warns_that_it_added_it_at_the_root_of_Compze_AllProjects_slnx_for_you_to_place() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("so it was added at the root of Compze.AllProjects.slnx", StringComparison.Ordinal));

      [XF] public void Compze_AllProjects_slnx_lists_it_at_its_root() =>
         TextOf(ScenarioRepository.AllProjectsSolution).Must().Be(Lines("<Solution>",
                                                                        """  <Folder Name="/Compze.Library/">""",
                                                                        """    <Project Path="src/Compze.Library/Compze.Library.csproj" />""",
                                                                        "  </Folder>",
                                                                        """  <Folder Name="/Compze.Other/">""",
                                                                        """    <Project Path="src/Compze.Other/Compze.Other.csproj" />""",
                                                                        "  </Folder>",
                                                                        """  <Project Path="src/Compze.Unrelated/Compze.Unrelated.csproj" />""",
                                                                        "</Solution>",
                                                                        ""));

      [XF] public void Compze_AllProjects_slnx_keeps_its_LF_line_endings() => Outcome.Repository.LineEndingsOf(ScenarioRepository.AllProjectsSolution).Must().Be(LineEndings.Lf);

      [XF] public void Compze_AllProjects_slnx_begins_with_no_byte_order_mark() =>
         Outcome.Repository.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark().Must().Satisfy(it => !it.Contains(ScenarioRepository.AllProjectsSolution));
   }

   /// <summary>Its name is Compze.Library's, which is in the repository already.</summary>
   public class and_a_sproj_has_its_name_already : When_a_library_is_created_whose_name_extends_another_s
   {
      protected override string CommandLine => "C-Create-Project -ProjectName Compze.Library";

      [XF] public void it_refuses_naming_the_folder_that_has_it() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("Project directory already exists with a .csproj file", StringComparison.Ordinal));

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }
}
