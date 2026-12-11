using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Split_Project;

/// <summary>
/// Compze.Library flex references Compze.Core, references a package, and has code in a subfolder, <c>Testing</c>. Compze.Application<br/>
/// references it. Compze.Library.slnx holds Compze.Library. FlexRef is synced. C-Split-Project splits Compze.Library.Testing off<br/>
/// Compze.Library, with <c>-SplitProjectReferencesSourceProject</c>.
/// </summary>
[ChecksTheRepositoryAfterTheCommand]
public class When_a_library_is_split : DevScriptsCommandSpecification
{
   const string SplitProjectFile = "src/Compze.Library.Testing/Compze.Library.Testing.csproj";

   /// <summary>A package that is in the NuGet global packages folder wherever Compze is built, which the scenario's restore takes from there: it names no package source.</summary>
   const string PackageId = "Microsoft.VisualStudio.Threading.Analyzers";

   public When_a_library_is_split() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core");
      var library = repository.AddLibrary("Compze.Library");
      var application = repository.AddLibrary("Compze.Application");
      library.References(core);
      library.ReferencesPackage(PackageId, "18.12.1");
      library.AddClass("Testing/Fake.cs", "Fake");
      application.References(library);
      repository.AddSolution("Compze.Library.slnx", library);
      repository.SyncFlexRef();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Split-Project -SourceProject Compze.Library -SplitProject Compze.Library.Testing -SplitProjectReferencesSourceProject";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void it_creates_the_split_library_in_a_folder_of_its_own() => Outcome.Repository.Files.Must().Contain(SplitProjectFile);

   [XF] public void each_solution_that_holds_the_library_lists_the_split_library_after_it() =>
      new[] { ScenarioRepository.AllProjectsSolution, "Compze.Library.slnx" }.ToDictionary(it => it, TextOf)
                                                                            .Must().Satisfy(it => it.Values.All(solution => solution.IndexOf(SplitProjectFile, StringComparison.Ordinal)
                                                                                                                          > solution.IndexOf("src/Compze.Library/Compze.Library.csproj", StringComparison.Ordinal)));

   [XF] public void the_files_of_the_library_s_subfolder_named_for_it_move_into_it() =>
      new { Outcome.Repository.Folders, Outcome.Repository.Files }.Must().Satisfy(it => it.Files.Contains("src/Compze.Library.Testing/Fake.cs")
                                                                                     && !it.Folders.Contains("src/Compze.Library/Testing"));

   [XF] public void it_flex_references_what_the_library_references() =>
      TextOf(SplitProjectFile).Must().Satisfy(it => it.Contains("<!-- Compze.Core — flex reference -->", StringComparison.Ordinal)
                                                   && it.Contains(@"<ProjectReference Include=""..\Compze.Core\Compze.Core.csproj"" />", StringComparison.Ordinal));

   [XF] public void it_references_the_library_s_package() => TextOf(SplitProjectFile).Must().Contain($"""<PackageReference Include="{PackageId}" Version="18.12.1" />""");

   [XF] public void it_flex_references_the_library() =>
      TextOf(SplitProjectFile).Must().Satisfy(it => it.Contains("<!-- Compze.Library — flex reference -->", StringComparison.Ordinal)
                                                   && it.Contains(@"<ProjectReference Include=""..\Compze.Library\Compze.Library.csproj"" />", StringComparison.Ordinal));

   [XF] public void a_sproj_that_references_the_library_flex_references_the_split_library_too() =>
      TextOf("src/Compze.Application/Compze.Application.csproj").Must().Satisfy(it => it.Contains("<!-- Compze.Library.Testing — flex reference -->", StringComparison.Ordinal)
                                                                                   && it.Contains(@"<ProjectReference Include=""..\Compze.Library.Testing\Compze.Library.Testing.csproj"" />", StringComparison.Ordinal));

   [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_csproj_check_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_project_files_solutions_and_Directory_Build_props_keep_their_LF_line_endings() =>
      Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Lf));

   [XF] public void no_project_file_solution_or_Directory_Build_props_begins_with_a_byte_order_mark() =>
      Outcome.Repository.ProjectFilesSolutionsAndDirectoryBuildPropsThatBeginWithAByteOrderMark().Must().BeEmpty();

   /// <summary>Every project file, solution and <c>Directory.Build.props</c> has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_files_have_CRLF_line_endings : When_a_library_is_split
   {
      public and_its_files_have_CRLF_line_endings() => Given(repository => repository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps());

      [XF] public void the_files_it_had_keep_their_CRLF_line_endings() =>
         Outcome.Repository.LineEndingsOfTheProjectFilesSolutionsAndDirectoryBuildProps().Must().Satisfy(it => it.Where(file => file.Key != SplitProjectFile).All(file => file.Value == LineEndings.Crlf));
   }

   /// <summary><c>-SourceProjectReferencesSplitProject</c> in place of <c>-SplitProjectReferencesSourceProject</c>: the library is to reference the split library.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_the_library_is_to_reference_the_split_library : When_a_library_is_split
   {
      protected override string CommandLine => "C-Split-Project -SourceProject Compze.Library -SplitProject Compze.Library.Testing -SourceProjectReferencesSplitProject";

      [XF] public void the_library_flex_references_the_split_library() =>
         TextOf("src/Compze.Library/Compze.Library.csproj").Must().Satisfy(it => it.Contains("<!-- Compze.Library.Testing — flex reference -->", StringComparison.Ordinal)
                                                                                && it.Contains(@"<ProjectReference Include=""..\Compze.Library.Testing\Compze.Library.Testing.csproj"" />", StringComparison.Ordinal));

      [XF] public void the_split_library_does_not_reference_the_library() => TextOf(SplitProjectFile).Must().Satisfy(it => !it.Contains(@"Compze.Library\Compze.Library.csproj", StringComparison.Ordinal));

      [XF] public void the_solution_builds_with_the_library_referencing_the_split_library() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);
   }
}
