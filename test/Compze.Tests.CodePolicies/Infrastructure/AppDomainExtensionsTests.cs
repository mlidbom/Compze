using Compze.Must;

using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies.Infrastructure;

public static class AppDomainExtensionsTests
{
   public static class AllCompzeLibraryTypes
   {
      [XF]
      public static void ReturnsTypesFromEveryCompzeLibraryAssembly()
      {
         CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();

         var allTypes = AppDomain.CurrentDomain.AllCompzeLibraryTypes();
         var libraryAssemblies = AppDomain.CurrentDomain.AllCompzeLibraryAssemblies();

         libraryAssemblies.Must().NotBeEmpty();

         var assembliesWithTypes = allTypes
                                  .GroupBy(type => type.Assembly)
                                  .Select(group => group.Key)
                                  .ToList();

         var assembliesWithoutTypes = libraryAssemblies
                                     .Where(assembly => !assembliesWithTypes.Contains(assembly))
                                     .ToList();

         assembliesWithoutTypes.Must().BeEmpty();
      }

      [XF]
      public static void ReturnsBothPublicAndInternalTypes()
      {
         CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();

         var allTypes = AppDomain.CurrentDomain.AllCompzeLibraryTypes();

         var publicTypes = allTypes.Where(type => type.IsPublic || type.IsNestedPublic).ToList();
         var internalTypes = allTypes.Where(type => type is { IsPublic: false, IsNestedPublic: false, IsNestedPrivate: false, IsNestedFamily: false, IsNestedFamORAssem: false, IsNestedFamANDAssem: false }).ToList();

         publicTypes.Must().NotBeEmpty();
         internalTypes.Must().NotBeEmpty();
      }

      [XF]
      public static void ReturnsClasses()
      {
         CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();

         var allTypes = AppDomain.CurrentDomain.AllCompzeLibraryTypes();
         var classes = allTypes.Where(type => type.IsClass).ToList();

         classes.Must().NotBeEmpty();
      }

      [XF]
      public static void ReturnsStructs()
      {
         CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();

         var allTypes = AppDomain.CurrentDomain.AllCompzeLibraryTypes();
         var structs = allTypes.Where(type => type is { IsValueType: true, IsEnum: false }).ToList();

         structs.Must().NotBeEmpty();
      }

      [XF]
      public static void ReturnsInterfaces()
      {
         CompzeAssemblyLoader.EnsureAllCompzeAssembliesAreLoaded();

         var allTypes = AppDomain.CurrentDomain.AllCompzeLibraryTypes();
         var interfaces = allTypes.Where(type => type.IsInterface).ToList();

         interfaces.Must().NotBeEmpty();
      }
   }
}
