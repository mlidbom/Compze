using System.Reflection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>The serializers Compze's components build on Compze's serializer, which are internal: a test project may reach internals only if<br/>
/// its name says Internals (the code policy TestProjectInternalsVisibleToPolicy), so the benchmarks reach them by reflection.</summary>
static class InternalSerializers
{
   internal static readonly Type SnapshotSerializer = GetSerializerType("Compze.Teventive.MemoryImageStateStore._internal.TaggregateSnapshotSerializer, Compze.Teventive.MemoryImageStateStore");
   internal static readonly Type DocumentDbSerializer = GetSerializerType("Compze.DocumentDb._internal.DocumentDbSerializer, Compze.DocumentDb");
   internal static readonly Type TypermediaSerializer = GetSerializerType("Compze.Tessaging.Typermedia._private.TypermediaSerializer, Compze.Tessaging");
   internal static readonly Type TessagingSerializer = GetSerializerType("Compze.Tessaging.TessageBus._internal.TessagingSerializer, Compze.Tessaging");
   internal static readonly Type TeventStoreSerializer = GetSerializerType("Compze.Teventive.TeventStore._internal.TeventStoreSerializer, Compze.Teventive.TeventStore");

   ///<summary>Registers the <paramref name="serializer"/> with <paramref name="registrar"/>, as its component does.</summary>
   internal static void Register(Type serializer, IComponentRegistrar registrar) =>
      serializer.GetMethod("RegisterWith", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [registrar]);

   ///<summary>The method <paramref name="name"/> of <paramref name="serializer"/>, which takes <paramref name="parameters"/>.</summary>
   internal static MethodInfo GetMethod(Type serializer, string name, params Type[] parameters) =>
      serializer.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic, parameters)
   ?? throw new MissingMethodException(serializer.FullName, name);

   ///<summary>The generic method <paramref name="name"/> of <paramref name="serializer"/>.</summary>
   internal static MethodInfo GetGenericMethod(Type serializer, string name) =>
      serializer.GetMethods(BindingFlags.Instance | BindingFlags.NonPublic).Single(it => it.Name == name && it.IsGenericMethodDefinition);

   static Type GetSerializerType(string assemblyQualifiedName) => Type.GetType(assemblyQualifiedName, throwOnError: true)!;
}
