using System.Collections;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.TypeIdentifiers;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes a value that a member, an item or a root declares as an interface or an abstract class with a <c>$type</c> holding the<br/>
/// <see cref="TypeId"/> the <see cref="ITypeMap"/> gives its type, and reads it back as that type: any type the type map can identify,<br/>
/// such as a taggregate's wrapper tevent, a generic type closed over the tevent it wraps, in the history<br/>
/// <c>ITeventStoreReader.GetHistory</c> returns.</summary>
///<remarks>System.Text.Json's own polymorphism, which <see cref="PolymorphismThroughTheTypeMap"/> configures for a class that has instances<br/>
/// of its own, needs every derived type listed in advance, and the type map composes the ids of constructed generic types only when<br/>
/// asked. A value declared as an interface or an abstract class is never of the declared type itself, so this converter can write each<br/>
/// as its own type, with its <c>$type</c> first.</remarks>
///<remarks>Collections, Compze's ids, System.Text.Json's own <see cref="JsonNode"/> and types that name a converter of their own are left to<br/>
/// System.Text.Json.</remarks>
sealed class PolymorphismOfInterfacesAndAbstractClasses : JsonConverterFactory
{
   const string TypeIdPropertyName = "$type";

   readonly ITypeMap _typeMap;

   internal PolymorphismOfInterfacesAndAbstractClasses(ITypeMap typeMap) => _typeMap = typeMap;

   public override bool CanConvert(Type typeToConvert) =>
      typeToConvert is { IsInterface: true } or { IsAbstract: true, IsValueType: false }
   && !typeToConvert.ContainsGenericParameters
   && !IsACollection(typeToConvert)
   && !typeof(JsonNode).IsAssignableFrom(typeToConvert)
   && !EntityIds.CanConvert(typeToConvert)
   && !typeToConvert.IsDefined(typeof(JsonConverterAttribute), inherit: false);

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)TheConverterOfAType.MakeGenericMethod(typeToConvert).Invoke(this, parameters: null)!;

   static readonly MethodInfo TheConverterOfAType = typeof(PolymorphismOfInterfacesAndAbstractClasses).GetMethod(nameof(TheConverterOf), BindingFlags.Instance | BindingFlags.NonPublic)!;

   JsonConverter<TDeclared> TheConverterOf<TDeclared>() => new Converter<TDeclared>(_typeMap);

   static bool IsACollection(Type type) => type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);

   static readonly EntityIdJsonConverter EntityIds = new();

   sealed class Converter<TDeclared>(ITypeMap typeMap) : JsonConverter<TDeclared>
   {
      readonly ITypeMap _typeMap = typeMap;

      public override void Write(Utf8JsonWriter writer, TDeclared value, JsonSerializerOptions options)
      {
         var type = value!.GetType();
         var written = JsonSerializer.SerializeToNode(value, type, options);
         if(written is not JsonObject properties)
         {
            written?.WriteTo(writer, options);
            return;
         }

         var withItsTypeId = new JsonObject { [TypeIdPropertyName] = _typeMap.GetId(type).CanonicalString };
         foreach(var (name, property) in properties.ToList())
         {
            properties.Remove(name);
            withItsTypeId[name] = property;
         }

         withItsTypeId.WriteTo(writer, options);
      }

      public override TDeclared? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      {
         if(JsonNode.Parse(ref reader) is not JsonObject properties) return default;

         State.Assert(properties[TypeIdPropertyName] is JsonValue, () => $"A {typeToConvert.FullName} can't be read without the {TypeIdPropertyName} of its own type: {properties.ToJsonString()}");
         var type = _typeMap.GetId((string)properties[TypeIdPropertyName]!).Type;
         properties.Remove(TypeIdPropertyName);
         return (TDeclared?)properties.Deserialize(type, options);
      }
   }
}
