using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Compze.Serialization.SystemTextJson._private;
using Compze.TypeIdentifiers;

namespace Compze.Serialization.SystemTextJson._internal;

///<summary>The .NET type of each value in stored JSON, followed down from the type the whole value is stored as: through each member's<br/>
/// declared type, each collection's items' type and each <c>$type</c>, as Compze's serializer writes them.</summary>
sealed class TypesInStoredJson
{
   internal const string TypeIdPropertyName = "$type";
   internal const string ItemsPropertyName = "$values";

   readonly ITypeMap _typeMap;
   readonly JsonSerializerOptions _contracts;

   internal TypesInStoredJson(ITypeMap typeMap)
   {
      _typeMap = typeMap;
      _contracts = CompzesJsonSerializerOptions.For(typeMap);
   }

   ///<summary>How Compze's serializer writes a <paramref name="type"/>: its members, or its items.</summary>
   internal JsonTypeInfo ContractOf(Type type) => _contracts.GetTypeInfo(type);

   ///<summary>The type of <paramref name="json"/>, a value where a <paramref name="declared"/> is declared: the one its <c>$type</c> resolves to,<br/>
   /// where it has one.</summary>
   internal Type TypeOf(JsonObject json, Type declared) => TypeIdIn(json) ?? declared;

   ///<summary>The type the <c>$type</c> of <paramref name="json"/> resolves to, or null where it has none.</summary>
   internal Type? TypeIdIn(JsonObject json) =>
      json.TryGetPropertyValue(TypeIdPropertyName, out var typeId) && typeId is JsonValue value && value.TryGetValue<string>(out var persisted)
         ? _typeMap.GetId(persisted).Type
         : null;

   ///<summary>How a <paramref name="type"/> is written: as an object of members, a dictionary, a collection of items, or a value. A collection<br/>
   /// or a dictionary behind an interface, which Compze's serializer writes through a converter of its own, is still one.</summary>
   internal JsonTypeInfoKind KindOf(Type type) =>
      ContractOf(type).Kind switch
      {
         JsonTypeInfoKind.None when ValueTypeOfADictionary(type) is not null => JsonTypeInfoKind.Dictionary,
         JsonTypeInfoKind.None when ItemTypeOfAnEnumerable(type) is not null => JsonTypeInfoKind.Enumerable,
         var kind => kind
      };

   ///<summary>The type of <paramref name="member"/> in an object of a <paramref name="type"/>: a property's type, a dictionary's values' type,<br/>
   /// for the items a collection's <c>$type</c> is written beside, the collection itself, and otherwise <see cref="object"/>, which tells<br/>
   /// nothing of what is nested in it.</summary>
   internal Type TypeOfMember(Type type, string member) =>
      KindOf(type) switch
      {
         JsonTypeInfoKind.Object => ContractOf(type).Properties.FirstOrDefault(it => it.Name == member)?.PropertyType ?? typeof(object),
         JsonTypeInfoKind.Dictionary => ContractOf(type).ElementType ?? ValueTypeOfADictionary(type)!,
         JsonTypeInfoKind.Enumerable when member == ItemsPropertyName => type,
         _ => typeof(object)
      };

   ///<summary>The type of the items of a <paramref name="collection"/>, or <see cref="object"/> where it is no collection.</summary>
   internal Type ItemTypeOf(Type collection) =>
      ContractOf(collection) is { Kind: JsonTypeInfoKind.Enumerable, ElementType: {} itemType } ? itemType : ItemTypeOfAnEnumerable(collection) ?? typeof(object);

   static Type? ItemTypeOfAnEnumerable(Type type) =>
      type == typeof(string) ? null : type.IsArray ? type.GetElementType() : TheGenericArgumentsOf(type, typeof(IEnumerable<>))?[0];

   static Type? ValueTypeOfADictionary(Type type) =>
      (TheGenericArgumentsOf(type, typeof(IReadOnlyDictionary<,>)) ?? TheGenericArgumentsOf(type, typeof(IDictionary<,>)))?[1];

   ///<summary>The generic arguments of <paramref name="genericInterface"/> as <paramref name="type"/> is or implements it, or null where it doesn't.</summary>
   static Type[]? TheGenericArgumentsOf(Type type, Type genericInterface) =>
      (type.IsGenericType && type.GetGenericTypeDefinition() == genericInterface
          ? type
          : type.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == genericInterface))?.GetGenericArguments();
}
