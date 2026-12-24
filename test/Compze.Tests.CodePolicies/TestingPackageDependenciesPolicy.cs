using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>A consumer restoring a neutral testing package must choose its own SQL, container and transport implementations.
/// A DbPool provider package is one engine's: the DbPool service, which owns an instance of every engine, and its client, which the server
/// providers share, are no providers. Nor does a consumer of one store's samples restore another store.</summary>
public static class TestingPackageDependenciesPolicy
{
   [XF] public static void The_hosting_testing_packages_restore_no_concrete_providers() =>
      HostingTestingPackages.SelectMany(package => ForbiddenDependencyPaths(package, IsConcreteProvider))
        .Must().SequenceEqual(Array.Empty<string>());

   [XF] public static void The_core_of_the_serialization_samples_restores_no_store() =>
      ForbiddenDependencyPaths("Compze.Serialization.Testing", IsStore)
        .Must().SequenceEqual(Array.Empty<string>());

   [XF] public static void Teventives_stores_and_their_testing_packages_restore_neither_Tessaging_nor_the_document_db() =>
      TeventiveStorePackages.SelectMany(package => ForbiddenDependencyPaths(package, it => it is "Compze.Tessaging" or "Compze.DocumentDb"))
        .Must().SequenceEqual(Array.Empty<string>());

   [XF] public static void The_samples_of_the_tevents_taggregates_publish_through_Tessaging_restore_no_store_of_Teventives_nor_the_document_db() =>
      ForbiddenDependencyPaths("Compze.Teventive.Tessaging.Testing", it => it is "Compze.Teventive.TeventStore" or "Compze.Teventive.MemoryImageStateStore" or "Compze.DocumentDb")
        .Must().SequenceEqual(Array.Empty<string>());

   static readonly string[] TeventiveStorePackages =
   [
      "Compze.Teventive.MemoryImageStateStore", "Compze.Teventive.MemoryImageStateStore.Testing",
      "Compze.Teventive.TeventStore", "Compze.Teventive.TeventStore.Testing"
   ];

   static bool IsStore(string package) =>
      package.StartsWith("Compze.Tessaging", StringComparison.OrdinalIgnoreCase)
      || package.StartsWith("Compze.Teventive", StringComparison.OrdinalIgnoreCase)
      || package.StartsWith("Compze.DocumentDb", StringComparison.OrdinalIgnoreCase);

   const string DbPoolPrefix = "Compze.DbPool.";
   static readonly string[] NonProviderDbPoolPackages = ["Compze.DbPool.Service", "Compze.DbPool.ServiceClient"];

   static bool IsDbPoolProvider(string package) =>
      package.StartsWith(DbPoolPrefix, StringComparison.OrdinalIgnoreCase) && !NonProviderDbPoolPackages.Contains(package, StringComparer.OrdinalIgnoreCase);
   ///<summary>The prefixes of the SQL packages, each followed by an engine, such as <c>PostgreSql</c>, or by <c>Common</c>, which is no engine's.</summary>
   static readonly string[] SqlPrefixes = ["Compze.Sql.", "Compze.Internals.Sql."];
   static readonly string[] HostingTestingPackages = ["Compze.Hosting.Testing", "Compze.Tessaging.Hosting.Testing"];

   static readonly HashSet<string> OtherImplementations = new(StringComparer.OrdinalIgnoreCase)
   {
      "Microsoft.AspNetCore.App", "Autofac", "Microsoft.Extensions.DependencyInjection"
   };

   static readonly Dictionary<string, string> EngineByDriver = new(StringComparer.OrdinalIgnoreCase)
   {
      ["Microsoft.Data.SqlClient"] = "MicrosoftSql", ["System.Data.SqlClient"] = "MicrosoftSql",
      ["MySqlConnector"] = "MySql", ["MySql.Data"] = "MySql",
      ["Npgsql"] = "PostgreSql"
   };

   static bool IsConcreteProvider(string package) =>
      FindSqlEngine(package) is not null
      || (package.StartsWith("Compze.DependencyInjection.", StringComparison.OrdinalIgnoreCase)
       && !package.Equals("Compze.DependencyInjection.Extensions.Hosting", StringComparison.OrdinalIgnoreCase))
      || package.StartsWith("Compze.Tessaging.Transport.", StringComparison.OrdinalIgnoreCase)
      || OtherImplementations.Contains(package);

   static string? FindSqlEngine(string package)
   {
      if(IsDbPoolProvider(package)) return package[DbPoolPrefix.Length..];
      foreach(var prefix in SqlPrefixes)
         if(package.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !package.Equals(prefix + "Common", StringComparison.OrdinalIgnoreCase))
            return package[prefix.Length..];
      return EngineByDriver.GetValueOrDefault(package);
   }

   static IEnumerable<string> ForbiddenDependencyPaths(string root, Func<string, bool> forbidden)
   {
      var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
      var pending = new Queue<(string Package, string Path)>();
      pending.Enqueue((root, root));
      while(pending.TryDequeue(out var current))
      foreach(var dependency in DirectDependencies.GetFor(current.Package).Order(StringComparer.Ordinal))
      {
         if(!visited.Add(dependency)) continue;
         var path = $"{current.Path} -> {dependency}";
         if(forbidden(dependency)) yield return path;
         else pending.Enqueue((dependency, path));
      }
   }
}
