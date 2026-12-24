using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>A consumer of one of Teventive's stores restores neither Tessaging's engine nor the document db with it.</summary>
public static class StoreDependenciesPolicy
{
   [XF] public static void Teventives_stores_restore_neither_Tessaging_nor_the_document_db() =>
      TeventiveStorePackages.SelectMany(package => DependencyPaths.Find(package, it => it is "Compze.Tessaging" or "Compze.DocumentDb"))
        .Must().SequenceEqual(Array.Empty<string>());

   static readonly string[] TeventiveStorePackages = ["Compze.Teventive.MemoryImageStateStore", "Compze.Teventive.TeventStore"];
}
