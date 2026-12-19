using System.Text.Json.Serialization.Metadata;
using Compze.Contracts;
using Compze.TypeIdentifiers;
using static Compze.Contracts.Contract;

namespace Compze.Internals.Serialization._private;

///<summary>Refuses, when it would be written, a value of a derived class behind a member declared as a class that System.Text.Json's<br/>
/// polymorphism doesn't cover: System.Text.Json would write it as the declared class, without its <c>$type</c> and its own members, and it<br/>
/// would be read back as the declared class, without a word.</summary>
///<remarks>A class's derived types that the type map lists get <see cref="PolymorphismThroughTheTypeMap"/>'s polymorphism, and are written<br/>
/// with their <c>$type</c>. What remains is a derived type the type map can't identify, which isn't mapped, and a constructed generic type,<br/>
/// whose id the type map composes only when asked.</remarks>
sealed class RefuseValuesOfDerivedTypesWrittenAsTheirBase(ITypeMap typeMap)
{
   readonly ITypeMap _typeMap = typeMap;

   internal void Modify(JsonTypeInfo typeInfo)
   {
      //todo: a class with a mapped derived type has PolymorphismOptions, so this rule leaves it alone, and a value of an unmapped derived
      //   class behind it is refused by System.Text.Json's NotSupportedException, "Runtime type ... is not supported by polymorphic type ...",
      //   which doesn't say that the type isn't mapped and how to map it, as WhyItCantBeWritten does.
      if(typeInfo is not { Kind: JsonTypeInfoKind.Object, PolymorphismOptions: null } || typeInfo.Type is { IsSealed: true } or { IsValueType: true }) return;

      var declaredType = typeInfo.Type;
      var onSerializing = typeInfo.OnSerializing;
      typeInfo.OnSerializing = value =>
      {
         State.Assert(value.GetType() == declaredType, () => WhyItCantBeWritten(value.GetType(), declaredType));
         onSerializing?.Invoke(value);
      };
   }

   string WhyItCantBeWritten(Type valueType, Type declaredType) =>
      _typeMap.TryGetId(valueType, out _)
         ? $"A {valueType.FullName} can't be written where a {declaredType.FullName} is declared: System.Text.Json would write it as a {declaredType.Name}, without its $type "
         + $"and its own members. Compze's System.Text.Json serializer writes a constructed generic type with its $type only behind an interface or an abstract class: declare the member as one."
         : $"A {valueType.FullName} can't be written where a {declaredType.FullName} is declared: it is not mapped, so it can't be written with the $type it needs there, to be "
         + $"read back as a {valueType.Name}. Map it in its assembly's type mappings.";
}
