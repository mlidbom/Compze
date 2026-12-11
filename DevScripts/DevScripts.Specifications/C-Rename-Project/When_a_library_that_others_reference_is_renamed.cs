using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Rename_Project;

/// <summary>
/// Compze.Library uses Compze.Core's internals, and has an NCrunch project file. Compze.Application references it, and<br/>
/// Compze.Library.Specifications uses its internals. Compze.Library.slnx holds it and its specifications, and Compze.Application.slnx<br/>
/// holds Compze.Application alone. FlexRef is synced. C-Rename-Project renames Compze.Library to Compze.Renamed.
/// </summary>
[ChecksTheRepositoryAfterTheCommand]
public class When_a_library_that_others_reference_is_renamed : DevScriptsCommandSpecification
{
   const string OldProjectFile = "src/Compze.Library/Compze.Library.csproj";
   const string NewProjectFile = "src/Compze.Renamed/Compze.Renamed.csproj";

   public When_a_library_that_others_reference_is_renamed() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core");
      var library = repository.AddLibrary("Compze.Library");
      var application = repository.AddLibrary("Compze.Application");
      var specifications = repository.AddSpecifications("Compze.Library.Specifications");
      library.UsesTheInternalsOf(core);
      library.AddNCrunchProject();
      application.References(library);
      specifications.UsesTheInternalsOf(library);
      repository.AddSolution("Compze.Library.slnx", library, specifications);
      repository.AddSolution("Compze.Application.slnx", application);
      repository.SyncFlexRef();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Rename-Project -Old Compze.Library -New Compze.Renamed";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void its_project_file_carries_the_new_name_in_a_folder_renamed_to_match() => Outcome.Repository.Files.Must().Contain(NewProjectFile);

   [XF] public void its_old_folder_is_gone() => Outcome.Repository.Folders.Must().Satisfy(it => !it.Contains("src/Compze.Library"));

   [XF] public void its_code_files_are_in_the_renamed_folder() => Outcome.Repository.Files.Must().Contain("src/Compze.Renamed/Compze.Library.cs");

   [XF] public void its_code_keeps_its_namespace() => TextOf("src/Compze.Renamed/Compze.Library.cs").Must().Contain("namespace Compze.Library;");

   [XF] public void its_NCrunch_project_file_carries_the_new_name() => Outcome.Repository.Files.Must().Contain("src/Compze.Renamed/Compze.Renamed.v3.ncrunchproject");

   [XF] public void each_solution_that_listed_it_lists_the_renamed_project_file_instead() =>
      new[] { ScenarioRepository.AllProjectsSolution, "Compze.Library.slnx" }.ToDictionary(it => it, TextOf)
                                                                            .Must().Satisfy(it => it.Values.All(solution => solution.Contains(NewProjectFile, StringComparison.Ordinal)
                                                                                                                         && !solution.Contains(OldProjectFile, StringComparison.Ordinal)));

   [XF] public void a_sproj_that_referenced_it_flex_references_it_by_its_new_name() =>
      TextOf("src/Compze.Application/Compze.Application.csproj").Must().Be(Lines("""<Project Sdk="Microsoft.NET.Sdk">""",
                                                                               "  <PropertyGroup>",
                                                                               "    <Nullable>enable</Nullable>",
                                                                               "  </PropertyGroup>",
                                                                               "  <!-- Compze.Renamed — flex reference -->",
                                                                               """  <ItemGroup Condition="'$(UsePackageReference_Compze_Renamed)' == 'true'">""",
                                                                               """    <PackageReference Include="Compze.Renamed" Version="*-*" />""",
                                                                               "  </ItemGroup>",
                                                                               """  <ItemGroup Condition="'$(UsePackageReference_Compze_Renamed)' != 'true'">""",
                                                                               """    <ProjectReference Include="..\Compze.Renamed\Compze.Renamed.csproj" />""",
                                                                               "  </ItemGroup>",
                                                                               "</Project>",
                                                                               ""));

   [XF] public void a_sproj_in_another_folder_that_referenced_it_references_the_renamed_project_file() =>
      TextOf("test/Compze.Library.Specifications/Compze.Library.Specifications.csproj").Must().Satisfy(it => it.Contains(@"""..\..\src\Compze.Renamed\Compze.Renamed.csproj""", StringComparison.Ordinal)
                                                                                                         && !it.Contains(@"Compze.Library\Compze.Library.csproj", StringComparison.Ordinal));

   [XF] public void the_grant_of_access_to_internals_that_named_it_names_it_by_its_new_name() =>
      TextOf("src/Compze.Core/Compze.Core.csproj").Must().Satisfy(it => it.Contains("""<InternalsVisibleTo Include="Compze.Renamed" />""", StringComparison.Ordinal)
                                                                       && !it.Contains("""<InternalsVisibleTo Include="Compze.Library" />""", StringComparison.Ordinal));

   [XF] public void the_grant_of_access_to_its_internals_is_as_it_was() =>
      TextOf(NewProjectFile).Must().Contain("""<InternalsVisibleTo Include="Compze.Library.Specifications" />""");

   [XF] public void Directory_Build_props_has_FlexRef_s_property_for_it_by_its_new_name_only() =>
      TextOf("Directory.Build.props").Must().Satisfy(it => it.Contains("<UsePackageReference_Compze_Renamed ", StringComparison.Ordinal)
                                                         && !it.Contains("UsePackageReference_Compze_Library", StringComparison.Ordinal));

   [XF] public void the_NCrunch_solution_of_a_solution_that_leaves_it_out_takes_its_package_by_its_new_name() =>
      TextOf("Compze.Application.v3.ncrunchsolution").Must().Satisfy(it => it.Contains("<Value>UsePackageReference_Compze_Renamed = true</Value>", StringComparison.Ordinal)
                                                                         && !it.Contains("UsePackageReference_Compze_Library", StringComparison.Ordinal));

   [XF] public void a_sproj_whose_name_begins_with_its_name_keeps_its_name() =>
      Outcome.Repository.Files.Must().Contain("test/Compze.Library.Specifications/Compze.Library.Specifications.csproj");

   [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_csproj_check_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings() =>
      Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Lf));

   [XF] public void no_project_file_solution_or_Directory_Build_props_begins_with_a_byte_order_mark() =>
      Outcome.Repository.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark().Must().BeEmpty();

   /// <summary>Every project file, solution and <c>Directory.Build.props</c> has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_files_have_CRLF_line_endings : When_a_library_that_others_reference_is_renamed
   {
      public and_its_files_have_CRLF_line_endings() => Given(repository => repository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps());

      [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_CRLF_line_endings() =>
         Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Crlf));
   }

   /// <summary>A library named Compze.Renamed, the new name, is in the repository already.</summary>
   public class and_a_sproj_has_the_new_name_already : When_a_library_that_others_reference_is_renamed
   {
      public and_a_sproj_has_the_new_name_already() => Given(repository =>
      {
         repository.AddLibrary("Compze.Renamed");
         repository.SyncFlexRef();
         repository.Commit("Add Compze.Renamed");
      });

      [XF] public void it_refuses_naming_the_folder_that_has_the_name() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("Target project directory already exists", StringComparison.Ordinal)
                                                         && it.PrintedText.Contains("Compze.Renamed", StringComparison.Ordinal));

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }
}
