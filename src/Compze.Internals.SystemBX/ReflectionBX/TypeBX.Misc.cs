using System.Reflection;
using Compze.Contracts;
using EnumerableBX = Compze.Internals.SystemBX.CollectionsBX.GenericBX.EnumerableBX;

namespace Compze.Internals.SystemBX.ReflectionBX;

/// <summary>A collection of extensions to work with <see cref="Type"/></summary>
public static partial class TypeBX
{
   public static TypeMethods Methods(this Type type) => new(type);
}

public class TypeMethods(Type type)
{
   readonly Type _type = type;

   MethodInfo GetToString() => _type.GetMethod("ToString", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null)._assert().NotNull();

   static readonly IReadOnlySet<Type> NoMeaningfulOverrideTypes = EnumerableBX.OfTypes<object, ValueType, Enum>().ToHashSet();
   public bool HasMeaningfulToStringOverride() => !NoMeaningfulOverrideTypes.Contains(GetToString().DeclaringType._assert().NotNull());
}
