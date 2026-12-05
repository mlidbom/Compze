using System.Reflection;
using Compze.Internals.SystemCE;

namespace Compze.Tests.CodePolicies.Infrastructure;

static class AppDomainExtensions
{
   extension(AppDomain @this)
   {
      ///<summary>Every assembly of the Compze fproj currently loaded, one of a project of <see cref="CompzeRepository"/> — the set the<br/>
      /// code policies scan. <see cref="AssemblyScanCoveragePolicy"/> guards that this set covers the whole repo.</summary>
      ///<remarks>Not every loaded assembly whose name starts with <c>Compze.</c>: Compze's tests load DbPool's from its packages, and<br/>
      /// DbPool, an fproj of its own, is policed in its own repository.</remarks>
      public IReadOnlyList<Assembly> AllCompzeAssemblies() =>
         [
            .. @this.GetAssemblies()
                    .Where(IsCompzeAssembly)
         ];

      public IReadOnlyList<Type> AllCompzeTypes() =>
         [
            .. @this.AllCompzeAssemblies()
                    .SelectMany(assembly => assembly.GetTypes())
         ];

      ///<summary>The loaded Compze library assemblies — the shipped packages the code policies govern.<br/>
      /// Test assemblies (<c>*.Tests*</c>, <c>*.Specifications</c>, <c>*.InternalSpecifications</c>) are not policed.</summary>
      public IReadOnlyList<Assembly> AllCompzeLibraryAssemblies() =>
         [
            .. @this.GetAssemblies()
                    .Where(IsCompzeLibraryAssembly)
         ];

      ///<summary>Every type in the loaded Compze library assemblies — see <see cref="AllCompzeLibraryAssemblies"/>.</summary>
      public IReadOnlyList<Type> AllCompzeLibraryTypes() =>
         [
            .. @this.AllCompzeLibraryAssemblies()
                    .SelectMany(assembly => assembly.GetTypes())
         ];
   }

   static bool IsCompzeAssembly(Assembly assembly) => !assembly.IsDynamic && CompzeRepository.IsRepoProject(assembly.GetName().Name!);

   static bool IsCompzeLibraryAssembly(Assembly assembly)
   {
      var name = assembly.GetName().Name!;
      return IsCompzeAssembly(assembly) && !name.ContainsOrdinal(".Tests") && !name.EndsWithOrdinal("Specifications");
   }
}
