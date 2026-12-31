using Compze.Tests.CodePolicies.Infrastructure;
using Compze.Must;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>Guards the code policies' blind spots: every policy in this project inspects the Compze assemblies loaded beside the
/// test assembly, and an assembly that is not loaded is silently exempt from every policy. These guards make the loaded set
/// provably cover the repo.</summary>
///<remarks>Together they require the assembly of every project directly under <c>src/</c> and <c>test/</c>. A failure's fix is always the
/// same: add the named project as a project reference of <c>Compze.Tests.CodePolicies</c>.</remarks>
public static class AssemblyScanCoveragePolicy
{
   [XF] public static void Every_src_projects_assembly_is_loaded_for_scanning()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      var loadedAssemblyNames = AppDomain.CurrentDomain.AllCompzeAssemblies().Select(it => it.GetName().Name!).ToHashSet(StringComparer.Ordinal);

      var violations = CompzeRepository.LibraryProjectNames
                                       .Where(projectName => !loadedAssemblyNames.Contains(projectName))
                                       .Select(projectName => $"{projectName} is not loaded for scanning")
                                       .Order(StringComparer.Ordinal)
                                       .ToList();

      violations.Must().SequenceEqual(Array.Empty<string>());
   }

   ///<summary><see cref="ProductionComponentSubstitutionPolicy"/> inspects what the test projects themselves declare, so a test
   /// project whose assembly is not loaded is exempt from it — and a test double is exactly the kind of thing that hides in the
   /// project nobody wired up for scanning.</summary>
   [XF] public static void Every_test_projects_assembly_is_loaded_for_scanning()
   {
      CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();
      var loadedAssemblyNames = AppDomain.CurrentDomain.AllCompzeAssemblies().Select(it => it.GetName().Name!).ToHashSet(StringComparer.Ordinal);

      var violations = CompzeRepository.TestProjectNames
                                       .Where(projectName => !loadedAssemblyNames.Contains(projectName))
                                       .Select(projectName => $"{projectName} is not loaded for scanning")
                                       .Order(StringComparer.Ordinal)
                                       .ToList();

      violations.Must().SequenceEqual(Array.Empty<string>());
   }
}
