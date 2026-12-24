namespace Compze.Tests.CodePolicies.Infrastructure;

///<summary>The ways a project or package comes to depend on another, through its <see cref="DirectDependencies"/> and theirs.</summary>
static class DependencyPaths
{
   ///<summary>A path, such as <c>A -> B -> C</c>, from <paramref name="root"/> to each project or package it depends on, directly or not, that<br/>
   /// <paramref name="isSought"/>. What a sought one depends on isn't searched.</summary>
   public static IEnumerable<string> Find(string root, Func<string, bool> isSought)
   {
      var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { root };
      var pending = new Queue<(string Package, string Path)>();
      pending.Enqueue((root, root));
      while(pending.TryDequeue(out var current))
      foreach(var dependency in DirectDependencies.GetFor(current.Package).Order(StringComparer.Ordinal))
      {
         if(!visited.Add(dependency)) continue;
         var path = $"{current.Path} -> {dependency}";
         if(isSought(dependency)) yield return path;
         else pending.Enqueue((dependency, path));
      }
   }
}
