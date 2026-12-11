using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Ensure_CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders;

/// <summary>
/// Compze.Library references Compze.Core, which FlexRef's sync has made a flex reference, and has an example in its <c>_docs</c> folder<br/>
/// that it must not compile. Its project file has no section that excludes the example yet. The csproj check,<br/>
/// C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders, runs.
/// </summary>
[ChecksTheRepositoryAfterTheCommand]
public class When_a_library_has_a_docs_folder_and_a_flex_reference : DevScriptsCommandSpecification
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

   static readonly string[] FlexReferenceToCompzeCore =
   [
      "  <!-- Compze.Core — flex reference -->",
      """  <ItemGroup Condition="'$(UsePackageReference_Compze_Core)' == 'true'">""",
      """    <PackageReference Include="Compze.Core" Version="*-*" />""",
      "  </ItemGroup>",
      """  <ItemGroup Condition="'$(UsePackageReference_Compze_Core)' != 'true'">""",
      """    <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" />""",
      "  </ItemGroup>"
   ];

   static readonly string[] ProjectStart = ["""<Project Sdk="Microsoft.NET.Sdk">""", "  <PropertyGroup>", "    <Nullable>enable</Nullable>", "  </PropertyGroup>"];
   const string ProjectEnd = "</Project>";

   public When_a_library_has_a_docs_folder_and_a_flex_reference() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core");
      var library = repository.AddLibrary("Compze.Library");
      library.References(core);
      library.AddDocsExample();
      repository.SyncFlexRef();
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Ensure-CsprojfilesExcludeCsFilesFromProjectsInSubfoldersAndDocsFolders";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void it_changes_only_the_project_file_of_the_library() => Outcome.ChangedFiles.Must().SequenceEqual([$" M {LibraryProjectFile}"]);

   [XF] public void the_library_compiles_none_of_its_docs_examples_and_shows_them_in_a_section_before_its_flex_reference() =>
      TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, ..DocsSection, ..FlexReferenceToCompzeCore, ProjectEnd, ""]));

   [XF] public void C_FlexRef_Sync_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_csproj_check_run_again_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

   [XF] public void the_solution_builds() => Outcome.Build.Must().Satisfy(it => it.ExitCode == 0);

   [XF] public void the_library_s_project_file_keeps_its_LF_line_endings() => Outcome.Repository.LineEndingsOf(LibraryProjectFile).Must().Be(LineEndings.Lf);

   /// <summary>The library's project file has CRLF line endings, as FlexRef's sync wrote them before FlexRef 0.8.7, and a checkout made with <c>core.autocrlf</c> has them.</summary>
   public class and_its_project_file_has_CRLF_line_endings : When_a_library_has_a_docs_folder_and_a_flex_reference
   {
      public and_its_project_file_has_CRLF_line_endings() => Given(repository => repository.GiveCrlfLineEndingsToTheProjectFilesSolutionsAndDirectoryBuildProps());

      [XF] public void the_library_s_project_file_keeps_its_CRLF_line_endings() => Outcome.Repository.LineEndingsOf(LibraryProjectFile).Must().Be(LineEndings.Crlf);
   }

   /// <summary>The library's project file has the section, after its flex reference, where the csproj check put a new section before 2026-12-11.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_its_docs_section_stands_after_its_flex_reference : When_a_library_has_a_docs_folder_and_a_flex_reference
   {
      public and_its_docs_section_stands_after_its_flex_reference() => Given(repository =>
      {
         repository.WriteFile(LibraryProjectFile, [..ProjectStart, ..FlexReferenceToCompzeCore, ..DocsSection, ProjectEnd]);
         repository.Commit("The section after the flex reference");
      });

      [XF] public void the_section_moves_before_the_flex_reference() =>
         TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, ..DocsSection, ..FlexReferenceToCompzeCore, ProjectEnd, ""]));

      [XF] public void C_FlexRef_Sync_then_leaves_the_section_where_it_is() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });
   }

   /// <summary>The library's project file is indented with three spaces, as Compze's .editorconfig says, where the scenario's are indented with two.</summary>
   [ChecksTheRepositoryAfterTheCommand]
   public class and_its_project_file_is_indented_with_three_spaces : When_a_library_has_a_docs_folder_and_a_flex_reference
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

      static readonly string[] FlexReferenceToCompzeCoreWithThreeSpaces =
      [
         "   <!-- Compze.Core — flex reference -->",
         """   <ItemGroup Condition="'$(UsePackageReference_Compze_Core)' == 'true'">""",
         """      <PackageReference Include="Compze.Core" Version="*-*" />""",
         "   </ItemGroup>",
         """   <ItemGroup Condition="'$(UsePackageReference_Compze_Core)' != 'true'">""",
         """      <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" />""",
         "   </ItemGroup>"
      ];

      static readonly string[] ProjectStartWithThreeSpaces = ["""<Project Sdk="Microsoft.NET.Sdk">""", "   <PropertyGroup>", "      <Nullable>enable</Nullable>", "   </PropertyGroup>"];

      public and_its_project_file_is_indented_with_three_spaces() => Given(repository =>
      {
         repository.WriteFile(LibraryProjectFile, [..ProjectStartWithThreeSpaces, ..FlexReferenceToCompzeCoreWithThreeSpaces, ProjectEnd]);
         repository.Commit("Three spaces");
      });

      [XF] public void the_section_is_indented_with_three_spaces_too() =>
         TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStartWithThreeSpaces, ..DocsSectionWithThreeSpaces, ..FlexReferenceToCompzeCoreWithThreeSpaces, ProjectEnd, ""]));

      [XF] public void C_FlexRef_Sync_then_finds_nothing_left_to_change() => Outcome.FlexRefSyncAfterIt.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });

      [XF] public void the_csproj_check_run_again_then_finds_nothing_left_to_change() => Outcome.CsprojCheckAfterTheSync.Must().Satisfy(it => it is { Run.ExitCode: 0, ChangedFiles.Count: 0 });
   }

   /// <summary>The csproj check has run, and its section is committed.</summary>
   public class and_the_section_is_there_already : When_a_library_has_a_docs_folder_and_a_flex_reference
   {
      public and_the_section_is_there_already() => Given(repository =>
      {
         repository.RunDevScriptsCommand(CommandLine);
         repository.Commit("The section");
      });

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>The csproj check has run, and its section is committed. Then the library's <c>_docs</c> folder is deleted.</summary>
   public class and_the_docs_folder_is_gone_since_the_section_was_written : When_a_library_has_a_docs_folder_and_a_flex_reference
   {
      public and_the_docs_folder_is_gone_since_the_section_was_written() => Given(repository =>
      {
         repository.RunDevScriptsCommand(CommandLine);
         repository.Commit("The section");
         Directory.Delete(Path.Combine(repository.Root, "src/Compze.Library/_docs"), recursive: true);
         repository.Commit("Remove the docs");
      });

      [XF] public void the_section_is_removed() => TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, ..FlexReferenceToCompzeCore, ProjectEnd, ""]));
   }
}
