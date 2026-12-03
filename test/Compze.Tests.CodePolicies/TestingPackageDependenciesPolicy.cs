using Compze.Must;
using Compze.Tests.CodePolicies.Infrastructure;
using Compze.xUnitBDD;

namespace Compze.Tests.CodePolicies;

///<summary>A consumer restoring a neutral testing package must choose its own SQL, container, serialization and transport implementations.
/// A DbPool provider is allowed the driver of the engine it supports. The DbPool service, which owns an instance of every engine, and its
/// client, which the server providers share, are no providers.</summary>
public static class TestingPackageDependenciesPolicy
{
   [XF] public static void The_hosting_testing_packages_restore_no_concrete_providers() =>
      HostingTestingPackages.SelectMany(package => ForbiddenDependencyPaths(package, IsConcreteProvider))
        .Must().SequenceEqual(Array.Empty<string>());

   [XF] public static void Each_database_pool_restores_only_its_own_engine() =>
      CompzeRepository.LibraryProjectNames.Where(IsADbPoolProvider)
                     .SelectMany(pool => ForbiddenDependencyPaths(pool, package =>
                        SqlEngineOf(package) is {} engine && !engine.Equals(pool[DbPoolPrefix.Length..], StringComparison.OrdinalIgnoreCase)))
                     .Must().SequenceEqual(Array.Empty<string>());

   const string DbPoolPrefix = "Compze.DbPool.";
   static readonly string[] DbPoolPackagesThatAreNoProviders = ["Compze.DbPool.Service", "Compze.DbPool.ServiceClient"];

   static bool IsADbPoolProvider(string package) =>
      package.StartsWith(DbPoolPrefix, StringComparison.OrdinalIgnoreCase) && !DbPoolPackagesThatAreNoProviders.Contains(package, StringComparer.OrdinalIgnoreCase);
   const string SqlPrefix = "Compze.Sql.";
   static readonly string[] HostingTestingPackages = ["Compze.Hosting.Testing", "Compze.Tessaging.Hosting.Testing"];

   static readonly HashSet<string> OtherImplementations = new(StringComparer.OrdinalIgnoreCase)
   {
      "Microsoft.AspNetCore.App", "Newtonsoft.Json", "Autofac", "DryIoc", "DryIoc.dll", "LightInject", "Microsoft.Extensions.DependencyInjection"
   };

   static readonly Dictionary<string, string> EngineByDriver = new(StringComparer.OrdinalIgnoreCase)
   {
      ["Microsoft.Data.SqlClient"] = "MicrosoftSql", ["System.Data.SqlClient"] = "MicrosoftSql",
      ["MySqlConnector"] = "MySql", ["MySql.Data"] = "MySql",
      ["Npgsql"] = "PostgreSql", ["Microsoft.Data.Sqlite"] = "Sqlite", ["Microsoft.Data.Sqlite.Core"] = "Sqlite"
   };

   static bool IsConcreteProvider(string package) =>
      SqlEngineOf(package) is not null
      || (package.StartsWith("Compze.DependencyInjection.", StringComparison.OrdinalIgnoreCase)
       && !package.Equals("Compze.DependencyInjection.Extensions.Hosting", StringComparison.OrdinalIgnoreCase))
      || package.StartsWith("Compze.Serialization.", StringComparison.OrdinalIgnoreCase)
      || package.StartsWith("Compze.Tessaging.Transport.", StringComparison.OrdinalIgnoreCase)
      || OtherImplementations.Contains(package);

   static string? SqlEngineOf(string package)
   {
      if(IsADbPoolProvider(package)) return package[DbPoolPrefix.Length..];
      if(package.StartsWith(SqlPrefix, StringComparison.OrdinalIgnoreCase) && !package.Equals("Compze.Sql.Common", StringComparison.OrdinalIgnoreCase))
         return package[SqlPrefix.Length..];
      return EngineByDriver.GetValueOrDefault(package);
   }

   static IEnumerable<string> ForbiddenDependencyPaths(string root, Func<string, bool> forbidden)
   {
      var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
      var pending = new Queue<(string Package, string Path)>();
      pending.Enqueue((root, root));
      while(pending.TryDequeue(out var current))
      foreach(var dependency in DirectDependencies.Of(current.Package).Order(StringComparer.Ordinal))
      {
         if(!visited.Add(dependency)) continue;
         var path = $"{current.Path} -> {dependency}";
         if(forbidden(dependency)) yield return path;
         else pending.Enqueue((dependency, path));
      }
   }
}
