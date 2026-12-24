using System.Text.Json;
using Compze.Internals.Contracts;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Tests.CodePolicies.Infrastructure;

///<summary>The dependency edges NuGet restored for the policy assembly's target frameworks. Its restore graph travels
/// with the compiled tests, including into an NCrunch workspace. Project and package references appear under the same ids.</summary>
static class DirectDependencies
{
   static readonly IReadOnlyDictionary<string, HashSet<string>> ByProjectOrPackage = ReadRestoreGraph();

   ///<summary>The names of the projects and packages that <paramref name="projectOrPackageName"/> references directly.</summary>
   public static IReadOnlySet<string> GetFor(string projectOrPackageName)
   {
      State.Assert(ByProjectOrPackage.ContainsKey(projectOrPackageName),
                   () => $"The code policy restore graph doesn't list {projectOrPackageName}: make the test project depend on it, directly or not, so that the policies can judge it.");
      return ByProjectOrPackage[projectOrPackageName];
   }

   static IReadOnlyDictionary<string, HashSet<string>> ReadRestoreGraph()
   {
      var graphPath = Path.Combine(Path.GetDirectoryName(typeof(DirectDependencies).Assembly.Location)!, "CodePolicyRestoreGraph.json");
      using var graph = JsonDocument.Parse(File.ReadAllText(graphPath));
      var dependencies = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
      foreach(var target in graph.RootElement.GetProperty("targets").EnumerateObject())
      foreach(var library in target.Value.EnumerateObject())
      {
         var package = library.Name.Split('/')[0];
         if(!dependencies.TryGetValue(package, out var direct))
            dependencies.Add(package, direct = new HashSet<string>(StringComparer.OrdinalIgnoreCase));
         if(library.Value.TryGetProperty("dependencies", out var packages))
            direct.UnionWith(packages.EnumerateObject().Select(dependency => dependency.Name));

         if(library.Value.TryGetProperty("frameworkReferences", out var frameworks))
            foreach(var framework in frameworks.EnumerateArray())
            {
               var frameworkName = framework.GetString()!;
               direct.Add(frameworkName);
               dependencies.TryAdd(frameworkName, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            }
      }

      return dependencies;
   }
}
