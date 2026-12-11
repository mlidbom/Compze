using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Merge_Project;

/// <summary>
/// Compze.Library.Testing, beside Compze.Library in the flat layout, uses the internals of Compze.Library and Compze.Core, references<br/>
/// a package, has code in a subfolder, <c>Fakes</c>, and an NCrunch project file. Compze.Library.Specifications uses its internals, and<br/>
/// Compze.Application references both it and Compze.Library. Compze.Library.slnx holds Compze.Library, it and the specifications.<br/>
/// FlexRef is synced. C-Merge-Project merges it into its parent by name, Compze.Library.
/// </summary>
[ChecksTheRepositoryAfterTheCommand]
public class When_a_library_is_merged_into_the_library_its_name_extends : DevScriptsCommandSpecification
{
   const string LibraryProjectFile = "src/Compze.Library/Compze.Library.csproj";

   /// <summary>A package that is in the NuGet global packages folder wherever Compze is built, which the scenario's restore takes from there: it names no package source.</summary>
   const string PackageId = "Microsoft.VisualStudio.Threading.Analyzers";

   public When_a_library_is_merged_into_the_library_its_name_extends() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core");
      var library = repository.AddLibrary("Compze.Library");
      var testing = repository.AddLibrary("Compze.Library.Testing");
      var specifications = repository.AddSpecifications("Compze.Library.Specifications");
      var application = repository.AddLibrary("Compze.Application");
      testing.UsesTheInternalsOf(library);
      testing.UsesTheInternalsOf(core);
      testing.ReferencesPackage(PackageId, "18.12.1");
      testing.AddClass("Fakes/Fake.cs", "Fake");
      testing.AddNCrunchProject();
      specifications.UsesTheInternalsOf(testing);
      application.References(testing);
      application.References(library);
      repository.AddSolution("Compze.Library.slnx", library, testing, specifications);
      repository.SyncFlexRef();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Merge-Project -Project Compze.Library.Testing";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void its_code_files_move_into_the_library_s_folder_subfolders_and_all() =>
      Outcome.Repository.Files.Must().Satisfy(it => it.Contains("src/Compze.Library/Compze.Library.Testing.cs") && it.Contains("src/Compze.Library/Fakes/Fake.cs"));

   [XF] public void its_folder_is_gone_with_its_project_file_and_its_NCrunch_project_file() => Outcome.Repository.Folders.Must().Satisfy(it => !it.Contains("src/Compze.Library.Testing"));

   [XF] public void the_library_s_folder_holds_no_project_file_of_its() =>
      Outcome.Repository.Files.Must().Satisfy(it => !it.Any(file => file.StartsWith("src/Compze.Library/Compze.Library.Testing.", StringComparison.Ordinal) && !file.EndsWith(".cs", StringComparison.Ordinal)));

   [XF] public void no_solution_lists_it() =>
      new[] { ScenarioRepository.AllProjectsSolution, "Compze.Library.slnx" }.ToDictionary(it => it, TextOf)
                                                                            .Must().Satisfy(it => it.Values.All(solution => !solution.Contains("Compze.Library.Testing", StringComparison.Ordinal)));

   [XF] public void a_sproj_that_referenced_it_and_the_library_references_the_library_once() =>
      TextOf("src/Compze.Application/Compze.Application.csproj").Must().Satisfy(it => !it.Contains("Compze.Library.Testing", StringComparison.Ordinal)
                                                                                   && it.Split(@"<ProjectReference Include=""..\Compze.Library\Compze.Library.csproj"" />").Length == 2);

   [XF] public void a_sproj_that_used_its_internals_references_the_library_instead() =>
      TextOf("test/Compze.Library.Specifications/Compze.Library.Specifications.csproj").Must().Satisfy(it => !it.Contains("Compze.Library.Testing", StringComparison.Ordinal)
                                                                                                         && it.Contains(@"<ProjectReference Include=""..\..\src\Compze.Library\Compze.Library.csproj"" />", StringComparison.Ordinal));

   [XF] public void the_library_flex_references_what_it_referenced() =>
      TextOf(LibraryProjectFile).Must().Satisfy(it => it.Contains("<!-- Compze.Core — flex reference -->", StringComparison.Ordinal)
                                                     && it.Contains(@"<ProjectReference Include=""..\Compze.Core\Compze.Core.csproj"" />", StringComparison.Ordinal));

   [XF] public void the_library_does_not_reference_itself() => TextOf(LibraryProjectFile).Must().Satisfy(it => !it.Contains(@"Compze.Library\Compze.Library.csproj", StringComparison.Ordinal));

   [XF] public void the_library_references_its_package() => TextOf(LibraryProjectFile).Must().Contain($"""<PackageReference Include="{PackageId}" Version="18.12.1" />""");

   [XF] public void the_library_grants_access_to_its_internals_to_those_it_granted_it_to() =>
      TextOf(LibraryProjectFile).Must().Contain("""<InternalsVisibleTo Include="Compze.Library.Specifications" />""");

   [XF] public void the_library_s_grant_of_access_to_its_internals_to_it_goes() => TextOf(LibraryProjectFile).Must().Satisfy(it => !it.Contains("Compze.Library.Testing", StringComparison.Ordinal));

   [XF] public void the_grant_of_access_to_internals_that_named_it_names_the_library_instead() =>
      TextOf("src/Compze.Core/Compze.Core.csproj").Must().Satisfy(it => it.Contains("""<InternalsVisibleTo Include="Compze.Library" />""", StringComparison.Ordinal)
                                                                       && !it.Contains("Compze.Library.Testing", StringComparison.Ordinal));

   [XF] public void Directory_Build_props_has_no_FlexRef_property_for_it() => TextOf("Directory.Build.props").Must().Satisfy(it => !it.Contains("Compze_Library_Testing", StringComparison.Ordinal));

   [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_csproj_check_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings() =>
      Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Lf));

   [XF] public void no_project_file_solution_or_Directory_Build_props_begins_with_a_byte_order_mark() =>
      Outcome.Repository.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark().Must().BeEmpty();

   /// <summary>Every project file, solution and <c>Directory.Build.props</c> has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_files_have_CRLF_line_endings : When_a_library_is_merged_into_the_library_its_name_extends
   {
      public and_its_files_have_CRLF_line_endings() => Given(repository => repository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps());

      [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_CRLF_line_endings() =>
         Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Crlf));
   }

   /// <summary><c>-Folder Testing</c> names a folder of the library's for its files.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_Folder_names_a_folder_for_its_files : When_a_library_is_merged_into_the_library_its_name_extends
   {
      protected override string CommandLine => "C-Merge-Project -Project Compze.Library.Testing -Folder Testing";

      [XF] public void its_code_files_move_into_that_folder_of_the_library_s_subfolders_and_all() =>
         Outcome.Repository.Files.Must().Satisfy(it => it.Contains("src/Compze.Library/Testing/Compze.Library.Testing.cs") && it.Contains("src/Compze.Library/Testing/Fakes/Fake.cs"));

      [XF] public void the_solution_builds_with_its_files_in_that_folder() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);
   }

   /// <summary><c>-Into Compze.Core -Folder Testing</c> names another library to merge it into, and a folder of that library's for its files.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_Into_names_another_library : When_a_library_is_merged_into_the_library_its_name_extends
   {
      protected override string CommandLine => "C-Merge-Project -Project Compze.Library.Testing -Into Compze.Core -Folder Testing";

      [XF] public void its_code_files_move_into_that_folder_of_the_other_library_s() =>
         Outcome.Repository.Files.Must().Satisfy(it => it.Contains("src/Compze.Core/Testing/Compze.Library.Testing.cs") && it.Contains("src/Compze.Core/Testing/Fakes/Fake.cs"));

      [XF] public void the_other_library_flex_references_what_it_referenced() =>
         TextOf("src/Compze.Core/Compze.Core.csproj").Must().Satisfy(it => it.Contains("<!-- Compze.Library — flex reference -->", StringComparison.Ordinal)
                                                                          && !it.Contains("Compze.Library.Testing", StringComparison.Ordinal));

      [XF] public void the_grant_of_access_to_internals_that_named_it_names_the_other_library_instead() =>
         TextOf(LibraryProjectFile).Must().Satisfy(it => it.Contains("""<InternalsVisibleTo Include="Compze.Core" />""", StringComparison.Ordinal)
                                                        && !it.Contains("Compze.Library.Testing", StringComparison.Ordinal));

      [XF] public void the_solution_builds_with_its_code_in_the_other_library() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);
   }

   /// <summary>It has a changelog and a readme, which say what its package was and did.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_it_has_a_changelog_and_a_readme : When_a_library_is_merged_into_the_library_its_name_extends
   {
      public and_it_has_a_changelog_and_a_readme() => Given(repository =>
      {
         repository.WriteFile("src/Compze.Library.Testing/CHANGELOG.md", "# Compze.Library.Testing");
         repository.WriteFile("src/Compze.Library.Testing/README.md", "# Compze.Library.Testing");
         repository.Commit("Its changelog and readme");
      });

      [XF] public void they_are_left_in_its_folder() =>
         Outcome.Repository.Files.Must().Satisfy(it => it.Contains("src/Compze.Library.Testing/CHANGELOG.md") && it.Contains("src/Compze.Library.Testing/README.md"));

      [XF] public void it_warns_that_they_are_left_for_you_to_place() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 0 && it.PrintedText.Contains("Left CHANGELOG.md and README.md in", StringComparison.Ordinal));

      [XF] public void the_solution_builds_with_them_left_there() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);
   }

   /// <summary>It and the library each have a file named <c>Shared.cs</c>.</summary>
   public class and_a_file_of_its_would_overwrite_one_of_the_library_s : When_a_library_is_merged_into_the_library_its_name_extends
   {
      public and_a_file_of_its_would_overwrite_one_of_the_library_s() => Given(repository =>
      {
         repository.WriteFile("src/Compze.Library.Testing/Shared.cs", "namespace Compze.Library.Testing;");
         repository.WriteFile("src/Compze.Library/Shared.cs", "namespace Compze.Library;");
         repository.Commit("A file of the same name in each");
      });

      [XF] public void it_refuses_naming_the_file() => Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("would overwrite: Shared.cs", StringComparison.Ordinal));

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }
}
