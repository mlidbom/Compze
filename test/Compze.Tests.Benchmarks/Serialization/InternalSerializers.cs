using System.Reflection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>The serializers Compze's stores build on Compze's serializer, which are internal: test code may be granted internals only<br/>
/// if its name says that it tests them (<c>CompzeCodePolicies0004</c>, of Compze.CodePolicies.Analyzers), so the benchmarks reach them by<br/>
/// reflection.</summary>
static class InternalSerializers
{
   internal static readonly Type SnapshotSerializer = GetSerializerType("Compze.Teventive.MemoryImageStateStore._private.TaggregateSnapshotSerializer, Compze.Teventive.MemoryImageStateStore");
   internal static readonly Type DocumentDbSerializer = GetSerializerType("Compze.DocumentDb._private.DocumentDbSerializer, Compze.DocumentDb");
   internal static readonly Type TeventStoreSerializer = GetSerializerType("Compze.Teventive.TeventStore._private.TeventStoreSerializer, Compze.Teventive.TeventStore");

   ///<summary>Registers the <paramref name="serializer"/> with <paramref name="registrar"/>, as its component does.</summary>
   internal static void Register(Type serializer, IComponentRegistrar registrar) =>
      serializer.GetMethod("RegisterWith", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [registrar]);

   ///<summary>The method <paramref name="name"/> of <paramref name="serializer"/>, which takes <paramref name="parameters"/>.</summary>
   internal static MethodInfo GetMethod(Type serializer, string name, params Type[] parameters) =>
      serializer.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic, parameters)
   ?? throw new MissingMethodException(serializer.FullName, name);

   static Type GetSerializerType(string assemblyQualifiedName) => Type.GetType(assemblyQualifiedName, throwOnError: true)!;
}
