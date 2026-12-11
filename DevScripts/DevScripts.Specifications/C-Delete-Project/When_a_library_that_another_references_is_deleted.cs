using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Delete_Project;

/// <summary>
/// Compze.Library.Testing references Compze.Library, and Compze.Application references both, using Compze.Library's code and none of<br/>
/// Compze.Library.Testing's. Each is in a solution folder of its own in Compze.AllProjects.slnx, and Compze.Library.slnx holds<br/>
/// Compze.Library and Compze.Library.Testing. FlexRef is synced. C-Delete-Project deletes Compze.Library.Testing.
/// </summary>
[ChecksTheRepositoryAfterTheCommand]
public class When_a_library_that_another_references_is_deleted : DevScriptsCommandSpecification
{
   const string ApplicationProjectFile = "src/Compze.Application/Compze.Application.csproj";

   public When_a_library_that_another_references_is_deleted() => Given(repository =>
   {
      var library = repository.AddLibrary("Compze.Library", solutionFolder: "/Compze.Library/");
      var testing = repository.AddLibrary("Compze.Library.Testing", solutionFolder: "/Compze.Library.Testing/");
      var application = repository.AddLibrary("Compze.Application", solutionFolder: "/Compze.Application/");
      testing.References(library);
      application.ReferencesWithoutUsing(testing);
      application.References(library);
      repository.AddSolution("Compze.Library.slnx", library, testing);
      repository.AddSolution("Compze.Application.slnx", application);
      repository.SyncFlexRef();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Delete-Project -Project Compze.Library.Testing";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void its_folder_is_gone_with_every_file_in_it() =>
      new { Outcome.Repository.Folders, Outcome.Repository.Files }.Must().Satisfy(it => !it.Folders.Contains("src/Compze.Library.Testing")
                                                                                     && !it.Files.Any(file => file.StartsWith("src/Compze.Library.Testing/", StringComparison.Ordinal)));

   [XF] public void Compze_AllProjects_slnx_lists_it_no_more_nor_the_solution_folder_it_leaves_empty() =>
      TextOf(ScenarioRepository.AllProjectsSolution).Must().Be(Lines("<Solution>",
                                                                     """  <Folder Name="/Compze.Library/">""",
                                                                     """    <Project Path="src/Compze.Library/Compze.Library.csproj" />""",
                                                                     "  </Folder>",
                                                                     """  <Folder Name="/Compze.Application/">""",
                                                                     """    <Project Path="src/Compze.Application/Compze.Application.csproj" />""",
                                                                     "  </Folder>",
                                                                     "</Solution>",
                                                                     ""));

   [XF] public void another_solution_that_listed_it_lists_it_no_more() =>
      TextOf("Compze.Library.slnx").Must().Be(Lines("<Solution>", """  <Project Path="src/Compze.Library/Compze.Library.csproj" />""", "</Solution>", ""));

   [XF] public void the_sproj_that_referenced_it_references_it_no_more_neither_as_a_project_nor_as_a_package() =>
      TextOf(ApplicationProjectFile).Must().Satisfy(it => !it.Contains("Compze.Library.Testing", StringComparison.Ordinal) && !it.Contains("Compze_Library_Testing", StringComparison.Ordinal));

   [XF] public void the_sproj_that_referenced_it_keeps_its_other_flex_reference() =>
      TextOf(ApplicationProjectFile).Must().Satisfy(it => it.Contains("<!-- Compze.Library — flex reference -->", StringComparison.Ordinal)
                                                         && it.Contains(@"<ProjectReference Include=""..\Compze.Library\Compze.Library.csproj"" />", StringComparison.Ordinal));

   [XF] public void Directory_Build_props_has_no_FlexRef_property_for_it() => TextOf("Directory.Build.props").Must().Satisfy(it => !it.Contains("Compze_Library_Testing", StringComparison.Ordinal));

   [XF] public void the_NCrunch_solutions_name_it_no_more() =>
      Outcome.Repository.Files.Where(file => file.EndsWith(".v3.ncrunchsolution", StringComparison.Ordinal)).ToDictionary(file => file, TextOf)
             .Must().Satisfy(it => it.Values.All(ncrunchSolution => !ncrunchSolution.Contains("Compze_Library_Testing", StringComparison.Ordinal)));

   [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_csproj_check_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings() =>
      Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Lf));

   [XF] public void no_project_file_solution_or_Directory_Build_props_begins_with_a_byte_order_mark() =>
      Outcome.Repository.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark().Must().BeEmpty();

   /// <summary>Every project file, solution and <c>Directory.Build.props</c> has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_files_have_CRLF_line_endings : When_a_library_that_another_references_is_deleted
   {
      public and_its_files_have_CRLF_line_endings() => Given(repository => repository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps());

      [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_CRLF_line_endings() =>
         Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Crlf));
   }

   /// <summary>Compze.Core is in the repository too, and <c>-ReplaceReferencesWith Compze.Core</c> names it.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_ReplaceReferencesWith_names_another_library : When_a_library_that_another_references_is_deleted
   {
      public and_ReplaceReferencesWith_names_another_library() => Given(repository =>
      {
         repository.AddLibrary("Compze.Core", solutionFolder: "/Compze.Core/");
         repository.SyncFlexRef();
         repository.Commit("Add Compze.Core");
      });

      protected override string CommandLine => "C-Delete-Project -Project Compze.Library.Testing -ReplaceReferencesWith Compze.Core";

      [XF] public void the_sproj_that_referenced_it_flex_references_the_other_library_instead() =>
         TextOf(ApplicationProjectFile).Must().Satisfy(it => !it.Contains("Compze.Library.Testing", StringComparison.Ordinal)
                                                            && it.Contains("<!-- Compze.Core — flex reference -->", StringComparison.Ordinal)
                                                            && it.Contains(@"<ProjectReference Include=""..\Compze.Core\Compze.Core.csproj"" />", StringComparison.Ordinal));

      [XF] public void the_solution_builds_with_the_other_library_referenced() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);
   }
}
