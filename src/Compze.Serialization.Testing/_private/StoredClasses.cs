using System.Reflection;
using System.Runtime.CompilerServices;

namespace Compze.Serialization.Testing._private;

///<summary>The classes of the assemblies a consumer declares whose instances its stores persist.</summary>
static class StoredClasses
{
   ///<summary>The classes of <paramref name="assemblies"/> whose instances <paramref name="store"/> persists.</summary>
   internal static IEnumerable<Type> GetStoredClasses(IEnumerable<Assembly> assemblies, ISampledStore store) =>
      assemblies.SelectMany(it => it.GetTypes())
                .Where(it => it is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false } && !it.IsDefined(typeof(CompilerGeneratedAttribute)))
                .Where(store.IsStoredClass);
}
