using System.Reflection;
using System.Runtime.CompilerServices;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>The classes of the assemblies a consumer declares whose instances Compze's stores keep: the taggregates that are<br/>
/// <see cref="ISnapshotable{TSelf,TSnapshot}"/>, the <see cref="IExactlyOnceTessage"/>s and the <see cref="ITaggregateTeventWithIdentity"/>s,<br/>
/// which a tevent store, and Tessaging's delivery guarantees, require of a tevent.</summary>
static class ClassesTheStoresKeep
{
   ///<summary>The classes of <paramref name="assemblies"/> whose instances Compze's stores keep.</summary>
   internal static IEnumerable<Type> In(IEnumerable<Assembly> assemblies) =>
      assemblies.SelectMany(it => it.GetTypes())
                .Where(it => it is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false } && !it.IsDefined(typeof(CompilerGeneratedAttribute)))
                .Where(it => IsSnapshotable(it) || typeof(IExactlyOnceTessage).IsAssignableFrom(it) || typeof(ITaggregateTeventWithIdentity).IsAssignableFrom(it));

   static bool IsSnapshotable(Type type) => type.GetInterfaces().Any(it => it.IsGenericType && it.GetGenericTypeDefinition() == typeof(ISnapshotable<,>));
}
