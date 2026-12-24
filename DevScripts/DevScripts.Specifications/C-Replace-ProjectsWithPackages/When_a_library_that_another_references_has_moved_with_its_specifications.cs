using Compze.Must;
using Compze.xUnitBDD;
using DevScripts.Specifications.Scenarios;

namespace DevScripts.Specifications.C_Replace_ProjectsWithPackages;

/// <summary>
/// Compze.Core and Compze.Core.Specifications have moved to a repository of their own. Compze.Library references Compze.Core and<br/>
/// Compze.Other, which stay, as does Compze.Tests.CodePolicies, which references both specifications. C-Replace-ProjectsWithPackages<br/>
/// deletes the two, and is given the version of Compze.Core's package.
/// </summary>
public class When_a_library_that_another_references_has_moved_with_its_specifications : DevScriptsCommandSpecification
{
   const string LibraryProjectFile = "src/Compze.Library/Compze.Library.csproj";
   const string CodePoliciesProjectFile = "test/Compze.Tests.CodePolicies/Compze.Tests.CodePolicies.csproj";

   static readonly string[] ProjectStart = ["""<Project Sdk="Microsoft.NET.Sdk">""", "  <PropertyGroup>", "    <Nullable>enable</Nullable>", "  </PropertyGroup>"];
   const string ProjectEnd = "</Project>";

   public When_a_library_that_another_references_has_moved_with_its_specifications() => Given(repository =>
   {
      var core = repository.AddLibrary("Compze.Core", solutionFolder: "/Compze.Core/");
      var coreSpecifications = repository.AddSpecifications("Compze.Core.Specifications", solutionFolder: "/Compze.Core/");
      var other = repository.AddLibrary("Compze.Other", solutionFolder: "/Compze.Library/");
      repository.AddLibrary("Compze.Library", solutionFolder: "/Compze.Library/");
      var librarySpecifications = repository.AddSpecifications("Compze.Library.Specifications", solutionFolder: "/Compze.Library/");
      var codePolicies = repository.AddSpecifications("Compze.Tests.CodePolicies", solutionFolder: "/Compze.Library/");
      coreSpecifications.References(core);
      repository.WriteFile(LibraryProjectFile, [..ProjectStart,
                                                "  <ItemGroup>",
                                                """    <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" />""",
                                                $"""    <ProjectReference Include="..\{other.Name}\{other.Name}.csproj" />""",
                                                "  </ItemGroup>",
                                                ProjectEnd]);
      codePolicies.ReferencesWithoutUsing(coreSpecifications);
      codePolicies.ReferencesWithoutUsing(librarySpecifications);
      repository.Commit("The sprojs");
   });

   protected override string CommandLine => "C-Replace-ProjectsWithPackages -Project Compze.Core, Compze.Core.Specifications -PackageVersion @{ 'Compze.Core' = '$(CompzeCoreVersion)' }";

   [XF] public void it_succeeds_printing_nothing() => Outcome.Run.Must().Satisfy(it => it is { ExitCode: 0, PrintedLines.Count: 0 });

   [XF] public void their_folders_are_gone() =>
      Outcome.Repository.Folders.Must().Satisfy(it => !it.Contains("src/Compze.Core") && !it.Contains("test/Compze.Core.Specifications"));

   [XF] public void Compze_AllProjects_slnx_lists_them_no_more_nor_the_solution_folder_they_leave_empty() =>
      TextOf(ScenarioRepository.AllProjectsSolution).Must().NotContain("Compze.Core");

   [XF] public void a_sproj_that_referenced_the_library_references_its_package_at_the_version_given_and_retains_its_other_reference() =>
      TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart,
                                                  "  <ItemGroup>",
                                                  """    <PackageReference Include="Compze.Core" Version="$(CompzeCoreVersion)" />""",
                                                  "  </ItemGroup>",
                                                  "  <ItemGroup>",
                                                  """    <ProjectReference Include="..\Compze.Other\Compze.Other.csproj" />""",
                                                  "  </ItemGroup>",
                                                  ProjectEnd,
                                                  ""]));

   [XF] public void a_sproj_that_referenced_the_specifications_which_no_package_replaces_references_them_no_more_and_retains_its_other_reference() =>
      TextOf(CodePoliciesProjectFile).Must().Satisfy(it => !it.Contains("Compze.Core.Specifications", StringComparison.Ordinal)
                                                          && it.Contains(@"<ProjectReference Include=""..\Compze.Library.Specifications\Compze.Library.Specifications.csproj"" />", StringComparison.Ordinal));

   /// <summary>Every project file, solution and <c>Directory.Build.props</c> has CRLF line endings, as a checkout made with <c>core.autocrlf</c> has.</summary>
   public class and_its_files_have_CRLF_line_endings : When_a_library_that_another_references_has_moved_with_its_specifications
   {
      public and_its_files_have_CRLF_line_endings() => Given(repository => repository.ConvertBuildFilesToCrlf());

      [XF] public void the_project_files_solutions_and_Directory_Build_props_retain_their_CRLF_line_endings() =>
         Outcome.Repository.GetBuildFileLineEndings().Must().Satisfy(it => it.Values.All(endings => endings == LineEndings.Crlf));
   }

   /// <summary>Compze.Library references Compze.Core alone.</summary>
   public class and_the_sproj_that_referenced_the_library_references_nothing_else : When_a_library_that_another_references_has_moved_with_its_specifications
   {
      public and_the_sproj_that_referenced_the_library_references_nothing_else() => Given(repository =>
      {
         repository.WriteFile(LibraryProjectFile, [..ProjectStart, "  <ItemGroup>", """    <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" />""", "  </ItemGroup>", ProjectEnd]);
         repository.Commit("One reference");
      });

      [XF] public void it_is_left_with_the_package_reference_and_no_empty_item_group() =>
         TextOf(LibraryProjectFile).Must().Be(Lines([..ProjectStart, "  <ItemGroup>", """    <PackageReference Include="Compze.Core" Version="$(CompzeCoreVersion)" />""", "  </ItemGroup>", ProjectEnd, ""]));
   }

   /// <summary>The command is given no version of Compze.Core's package.</summary>
   public class and_the_version_of_its_package_is_not_given : When_a_library_that_another_references_has_moved_with_its_specifications
   {
      protected override string CommandLine => "C-Replace-ProjectsWithPackages -Project Compze.Core, Compze.Core.Specifications";

      [XF] public void it_rejects_the_command_naming_the_library_and_the_sproj_that_references_it_but_not_the_specifications() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("Compze.Core, referenced by Compze.Library.", StringComparison.Ordinal)
                                                         && !it.PrintedText.Contains("Compze.Core.Specifications", StringComparison.Ordinal));

      [XF] public void it_changes_no_file() => Outcome.ChangedFiles.Must().BeEmpty();
   }

   /// <summary>Compze.Library's reference to Compze.Core has metadata that only a project reference has.</summary>
   public class and_the_reference_to_it_has_metadata : When_a_library_that_another_references_has_moved_with_its_specifications
   {
      public and_the_reference_to_it_has_metadata() => Given(repository =>
      {
         repository.WriteFile(LibraryProjectFile, [..ProjectStart, "  <ItemGroup>", """    <ProjectReference Include="..\Compze.Core\Compze.Core.csproj" ReferenceOutputAssembly="false" />""", "  </ItemGroup>", ProjectEnd]);
         repository.Commit("A reference with metadata");
      });

      [XF] public void it_rejects_the_command_naming_the_project_file_and_the_library() =>
         Outcome.Run.Must().Satisfy(it => it.ExitCode == 1 && it.PrintedText.Contains("Compze.Library.csproj's reference to Compze.Core has metadata", StringComparison.Ordinal));

      [XF] public void it_deletes_no_sproj() => Outcome.Repository.Folders.Must().Contain("src/Compze.Core");
   }
}
