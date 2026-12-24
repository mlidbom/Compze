using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Ensure_CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders;

/// <summary>
/// Compze.Library references Compze.Core, and has an example in its <c>_docs</c> folder that it must not compile. Its project file<br/>
/// has no section that excludes the example yet. The csproj check,<br/>
/// C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders, runs.
/// </summary>
[VerifyRepositoryAfterCommand]
public class When_a_library_has_a_docs_folder : DevScriptsCommandSpecification
{
   const string LibraryProjectFile = "src/Compze.Library/Compze.Library.csproj";

   static readonly string[] DocsSection =
   [
      "  <!-- Exclude _docs files from compilation but keep them visible.",
      @"       This section is automatically maintained by DevScripts\C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders.ps1 -->",
      "  <ItemGroup>",
      """    <Compile Remove="_docs\**\*.cs" />""",
      """    <None Include="_docs\**\*.cs" />""",
      "  </ItemGroup>"
   ];

   static readonly string[] ReferenceToCompzeCore =
   [
      "  <ItemGroup>",
      """    <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" />""",
      "  </ItemGroup>"
   ];

   static readonly string[] ProjectStart = ["""<Project Sdk="Microsoft.NET.Sdk">""", "  <PropertyGroup>", "    <Nullable>enable</Nullable>", "  </PropertyGroup>"];
   const string ProjectEnd = "</Project>";

   public When_a_library_has_a_docs_folder() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core");
      var library = repository.AddLibrary("Compze.Library");
      library.References(core);
      library.AddDocsExample();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void it_changes_only_the_project_file_of_the_library() => Outcome.ChangedFiles.Must().SequenceEqual([$" M {LibraryProjectFile}"]);

   [XF] public void the_library_compiles_none_of_its_docs_examples_and_shows_them_in_a_section_at_the_end_of_its_project_file() =>
      TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, ..ReferenceToCompzeCore, ..DocsSection, ProjectEnd, ""]));

   [XF] public void the_csproj_check_run_again_finds_nothing_left_to_change() => Outcome.PostCommandCsprojCheck.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_library_s_project_file_retains_its_LF_line_endings() => Outcome.Repository.LineEndingsOf(LibraryProjectFile).Must().Be(LineEndings.Lf);

   /// <summary>The library's project file has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_project_file_has_CRLF_line_endings : When_a_library_has_a_docs_folder
   {
      public and_its_project_file_has_CRLF_line_endings() => Given(repository => repository.ConvertBuildFilesToCrlf());

      [XF] public void the_library_s_project_file_retains_its_CRLF_line_endings() => Outcome.Repository.LineEndingsOf(LibraryProjectFile).Must().Be(LineEndings.Crlf);
   }

   /// <summary>The library's project file has the section, before its reference, and names a <c>_docs</c> folder in it that is gone.</summary>
   public class and_an_outdated_docs_section_stands_before_its_reference : When_a_library_has_a_docs_folder
   {
      static readonly string[] OutdatedDocsSection = [..DocsSection.Select(line => line.Replace("_docs\\", "Removed\\_docs\\", StringComparison.Ordinal))];

      public and_an_outdated_docs_section_stands_before_its_reference() => Given(repository =>
      {
         repository.WriteFile(LibraryProjectFile, [..ProjectStart, ..OutdatedDocsSection, ..ReferenceToCompzeCore, ProjectEnd]);
         repository.Commit("An outdated section before the reference");
      });

      [XF] public void the_section_is_updated_where_it_stands() =>
         TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, ..DocsSection, ..ReferenceToCompzeCore, ProjectEnd, ""]));
   }

   /// <summary>The library's project file is indented with three spaces, as Compze's .editorconfig says, where the scenario's are indented with two.</summary>
   [VerifyRepositoryAfterCommand]
   public class and_its_project_file_is_indented_with_three_spaces : When_a_library_has_a_docs_folder
   {
      static readonly string[] DocsSectionWithThreeSpaces =
      [
         "   <!-- Exclude _docs files from compilation but keep them visible.",
         @"        This section is automatically maintained by DevScripts\C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders.ps1 -->",
         "   <ItemGroup>",
         """      <Compile Remove="_docs\**\*.cs" />""",
         """      <None Include="_docs\**\*.cs" />""",
         "   </ItemGroup>"
      ];

      static readonly string[] ReferenceToCompzeCoreWithThreeSpaces =
      [
         "   <ItemGroup>",
         """      <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" />""",
         "   </ItemGroup>"
      ];

      static readonly string[] ProjectStartWithThreeSpaces = ["""<Project Sdk="Microsoft.NET.Sdk">""", "   <PropertyGroup>", "      <Nullable>enable</Nullable>", "   </PropertyGroup>"];

      public and_its_project_file_is_indented_with_three_spaces() => Given(repository =>
      {
         repository.WriteFile(LibraryProjectFile, [..ProjectStartWithThreeSpaces, ..ReferenceToCompzeCoreWithThreeSpaces, ProjectEnd]);
         repository.Commit("Three spaces");
      });

      [XF] public void the_section_is_indented_with_three_spaces_too() =>
         TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStartWithThreeSpaces, ..ReferenceToCompzeCoreWithThreeSpaces, ..DocsSectionWithThreeSpaces, ProjectEnd, ""]));

      [XF] public void the_csproj_check_run_again_then_finds_nothing_left_to_change() => Outcome.PostCommandCsprojCheck.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });
   }

   /// <summary>The csproj check has run, and its section is committed.</summary>
   public class and_the_section_is_there_already : When_a_library_has_a_docs_folder
   {
      public and_the_section_is_there_already() => Given(repository =>
      {
         repository.RunDevScriptsCommand(CommandLine);
         repository.Commit("The section");
      });

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>The csproj check has run, and its section is committed. Then the library's <c>_docs</c> folder is deleted.</summary>
   public class and_the_docs_folder_is_gone_since_the_section_was_written : When_a_library_has_a_docs_folder
   {
      public and_the_docs_folder_is_gone_since_the_section_was_written() => Given(repository =>
      {
         repository.RunDevScriptsCommand(CommandLine);
         repository.Commit("The section");
         Directory.Delete(Path.Combine(repository.Root, "src/Compze.Library/_docs"), recursive: true);
         repository.Commit("Remove the docs");
      });

      [XF] public void the_section_is_removed() => TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, ..ReferenceToCompzeCore, ProjectEnd, ""]));
   }
}
