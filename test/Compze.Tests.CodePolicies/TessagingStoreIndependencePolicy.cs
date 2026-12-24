using Compze.Internals.Contracts;
using Compze.Must;
using Compze.SystemBX;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Tests.CodePolicies;

///<summary>Tessaging is to move to a repository of its own, without the stores: nothing of it, its test projects included, depends on Teventive<br/>
/// or on the document db, directly or through another project or package. The stores may depend on Tessaging.</summary>
public static class TessagingStoreIndependencePolicy
{
   ///<summary>Tessaging's test projects whose names don't begin as its libraries' names do.</summary>
   static readonly string[] OtherTestProjects = ["Compze.Tests.AbstractionsOnlyTapi", "Compze.Tests.AcrossMachines.Lab", "Compze.Tests.SameMachine.EndpointHostProcess"];

   [XF] public static void Nothing_of_Tessagings_depends_on_a_store() =>
      GetTessagingProjects().SelectMany(project => DependencyPaths.Find(project, IsStore))
                            .Must().SequenceEqual(Array.Empty<string>());

   static IReadOnlyList<string> GetTessagingProjects()
   {
      foreach(var project in OtherTestProjects)
         State.Assert(CompzeRepository.IsTestProject(project), () => $"The solution has no test project {project}: correct {nameof(TessagingStoreIndependencePolicy)}.{nameof(OtherTestProjects)}.");

      return
      [
         ..CompzeRepository.LibraryProjectNames.Concat(CompzeRepository.TestProjectNames)
                           .Where(project => project.StartsWithOrdinal("Compze.Tessaging") || project.StartsWithOrdinal("Compze.Hosting"))
                           .Concat(OtherTestProjects)
      ];
   }

   static bool IsStore(string project) => project.StartsWithOrdinal("Compze.Teventive") || project.StartsWithOrdinal("Compze.DocumentDb");
}
