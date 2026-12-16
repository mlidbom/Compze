using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions.Serialization._internal;
using Compze.Contracts;
using Compze.TypeIdentifiers;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes a value that a member, an item or a root declares as <see cref="object"/>, an interface or an abstract class with a <c>$type</c> holding the<br/>
/// <see cref="TypeId"/> the <see cref="ITypeMap"/> gives its type, and reads it back as that type, where <see cref="TypesTheTypeMapLists"/><br/>
/// can't list every type such a value can have: any type the type map can identify, such as a taggregate's wrapper tevent, a generic type<br/>
/// closed over the tevent it wraps, in the history <c>ITeventStoreReader.GetHistory</c> returns.</summary>
///<remarks>System.Text.Json's own polymorphism, which <see cref="PolymorphismThroughTheTypeMap"/> configures where the types can be listed,<br/>
/// needs every derived type listed in advance, and the type map composes the ids of constructed generic types only when asked. A value<br/>
/// declared as an interface or an abstract class is never of the declared type itself, so this converter can write each as its own type,<br/>
/// with its <c>$type</c> first. It writes through a <see cref="JsonNode"/>, which costs: hence System.Text.Json's polymorphism wherever it can do.</remarks>
///<remarks>A collection behind one of the BCL's collection interfaces is written as it is, with no <c>$type</c>, when it is read back as a<br/>
/// value of its very type: the <see cref="List{T}"/>, <see cref="HashSet{T}"/> or <see cref="Dictionary{TKey,TValue}"/> the interface is read<br/>
/// back as, which <see cref="CollectionInterfaces"/> names, or a list the compiler made for a collection expression, read back as the<br/>
/// <see cref="List{T}"/> of the same items: see <see cref="CollectionExpressionLists"/>. So its item types need no mapping. Any other<br/>
/// collection, such as an array, an immutable collection or a consumer's own, is written with its <c>$type</c>, its items beside it, and read<br/>
/// back as its own type. A collection stored with its <c>$type</c> reads back as that type, whatever it is. Magnus, 2026-12-09, on writing a<br/>
/// collection as System.Text.Json does by default "only if the underlying collection is one of the built in ones, or a collection<br/>
/// expression? IE, not a custom type?": "Yes".</remarks>
///<remarks>System.Text.Json's own <see cref="JsonNode"/> and types that name a converter of their own are left to System.Text.Json.</remarks>
sealed class PolymorphismOfInterfacesAndAbstractClasses : JsonConverterFactory
{
   const string TypeIdPropertyName = "$type";
   const string ItemsPropertyName = "$values";

   readonly ITypeMap _typeMap;
   readonly TypesTheTypeMapLists _types;

   internal PolymorphismOfInterfacesAndAbstractClasses(ITypeMap typeMap, TypesTheTypeMapLists types)
   {
      _typeMap = typeMap;
      _types = types;
   }

   public override bool CanConvert(Type typeToConvert) =>
      (typeToConvert == typeof(object) || typeToConvert is { IsInterface: true } or { IsAbstract: true, IsValueType: false })
   && !typeToConvert.ContainsGenericParameters
   && !typeof(JsonNode).IsAssignableFrom(typeToConvert)
   && !typeToConvert.IsDefined(typeof(JsonConverterAttribute), inherit: false)
   && !_types.ListsTheTypesOfEveryValueDeclaredAs(typeToConvert);

   public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
      (JsonConverter)TheConverterOfAType.MakeGenericMethod(typeToConvert).Invoke(this, parameters: null)!;

   static readonly MethodInfo TheConverterOfAType = typeof(PolymorphismOfInterfacesAndAbstractClasses).GetMethod(nameof(TheConverterOf), BindingFlags.Instance | BindingFlags.NonPublic)!;

   JsonConverter<TDeclared> TheConverterOf<TDeclared>() => new Converter<TDeclared>(_typeMap, this);

   ///<summary>Gives the contract of each type <see cref="IsReadStraightPastItsTypeId"/> a property named <c>$type</c> that is never written,<br/>
   /// and whose value is dropped. So <see cref="Converter{TDeclared}.Read"/> can read such an object straight from the reader, past the<br/>
   /// <c>$type</c> that <see cref="Converter{TDeclared}.WriteWithItsTypeId"/> wrote first, where Compze's options refuse a member the type doesn't have.</summary>
   ///<remarks>Runs after <see cref="PolymorphismThroughTheTypeMap"/>, which gives contracts their polymorphism.</remarks>
   internal void ReadPastTheTypeIdItWrites(JsonTypeInfo typeInfo)
   {
      if(!IsReadStraightPastItsTypeId(typeInfo)) return;

      var typeId = typeInfo.CreateJsonPropertyInfo(typeof(JsonElement), TypeIdPropertyName);
      typeId.Get = null;
      typeId.Set = (_, _) => {};
      typeInfo.Properties.Add(typeId);
   }

   ///<summary>Whether an object of the contract <paramref name="typeInfo"/> is read straight from the reader, past its <c>$type</c>, rather than<br/>
   /// from the object without it. Not when the contract has polymorphism of its own, which would read the <c>$type</c> as a discriminator it<br/>
   /// doesn't know, its own type not being among its derived types. Nor when the type is one <see cref="TypesTheTypeMapLists"/> lists, which<br/>
   /// may be among the derived types of another contract's polymorphism, whose derived types can't have a property named <c>$type</c>.</summary>
   bool IsReadStraightPastItsTypeId(JsonTypeInfo typeInfo) =>
      typeInfo is { Kind: JsonTypeInfoKind.Object, PolymorphismOptions: null } && !_types.Lists(typeInfo.Type);

   sealed class Converter<TDeclared>(ITypeMap typeMap, PolymorphismOfInterfacesAndAbstractClasses polymorphism) : JsonConverter<TDeclared>
   {
      readonly ITypeMap _typeMap = typeMap;
      readonly PolymorphismOfInterfacesAndAbstractClasses _polymorphism = polymorphism;

      static readonly CollectionWithoutATypeId? Collection = CollectionWithoutATypeId.For(typeof(TDeclared));

      ///<summary>Writes <paramref name="value"/> as it is where <see cref="CollectionWithoutATypeId.Includes"/> applies, and otherwise<br/>
      /// with the <c>$type</c> of its own type first.</summary>
      public override void Write(Utf8JsonWriter writer, TDeclared value, JsonSerializerOptions options)
      {
         var type = value!.GetType();
         if(Collection?.Includes(value) == true)
         {
            try { JsonSerializer.Serialize(writer, value, type, options); }
            catch(RefusedValue nested) { throw nested.Within(""); }
            return;
         }

         WriteWithItsTypeId(writer, value, options);
      }

      ///<summary>Writes <paramref name="value"/> with the <c>$type</c> of its own type first, then its members, or its items beside it, through a<br/>
      /// <see cref="JsonNode"/>. A list the compiler made for a collection expression, which has no <see cref="TypeId"/>, is written as the<br/>
      /// <see cref="List{T}"/> of its items.</summary>
      void WriteWithItsTypeId(Utf8JsonWriter writer, TDeclared value, JsonSerializerOptions options)
      {
         object valueWritten = value!;
         if(CollectionExpressionLists.Include(valueWritten.GetType())) valueWritten = CollectionExpressionLists.TheListOfItsItems(valueWritten);

         var type = valueWritten.GetType();
         if(UnionJsonContract.IsUnion(type)) throw new RefusedValue(UnionJsonContract.WhyItNeedsItsDeclaration(type));
         var typeId = TheTypeIdOf(type);
         JsonNode? written;
         try { written = JsonSerializer.SerializeToNode(valueWritten, type, options); }
         catch(RefusedValue nested) { throw nested.Within(""); }
         var withItsTypeId = new JsonObject { [TypeIdPropertyName] = typeId.CanonicalString };
         if(written is JsonObject properties)
         {
            foreach(var (name, property) in properties.ToList())
            {
               properties.Remove(name);
               withItsTypeId[name] = property;
            }
         } else
         {
            State.Assert(written is JsonArray, () => SingleValuesBehindADeclaredType.WhyOneCantBeWrittenAs(type, typeof(TDeclared)));
            withItsTypeId[ItemsPropertyName] = written;
         }

         withItsTypeId.WriteTo(writer, options);
      }

      ///<summary>The <see cref="TypeId"/> the <see cref="ITypeMap"/> gives <paramref name="type"/>. Where the type map refuses it, such as a type<br/>
      /// it doesn't map, or one that nothing reading stored data could build, like one of .NET's non-public types, its refusal is thrown again<br/>
      /// as a <see cref="RefusedValue"/>: so the message names the member that holds the value.</summary>
      TypeId TheTypeIdOf(Type type)
      {
         try { return _typeMap.GetId(type); }
         catch(InvalidOperationException refused) { throw new RefusedValue(refused.Message, refused); }
      }

      ///<summary>Reads a collection that has no <c>$type</c> as <see cref="CollectionWithoutATypeId.TypeReadBackAs"/>.<br/>
      /// Otherwise reads the <c>$type</c> that <see cref="WriteWithItsTypeId"/> wrote first, then the value as that type: the items it<br/>
      /// wrapped beside its <c>$type</c>, or else the object, straight from the reader, which passes over the <c>$type</c><br/>
      /// as the property <see cref="ReadPastTheTypeIdItWrites"/> gives the type's contract, where <see cref="IsReadStraightPastItsTypeId"/>,<br/>
      /// and otherwise from the object without its <c>$type</c>.</summary>
      public override TDeclared? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      {
         try { return ReadValue(ref reader, typeToConvert, options); }
         catch(RefusedValue nested) { throw nested.Within(""); }
      }

      TDeclared? ReadValue(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      {
         if(reader.TokenType == JsonTokenType.Null) return default;
         if(Collection != null)
         {
            if(Collection.IsTheEmptyByteArray(reader)) return (TDeclared)(object)new List<byte>();
            if(HasNoTypeId(reader)) return (TDeclared?)JsonSerializer.Deserialize(ref reader, Collection.TypeReadBackAs, options);
         }

         var type = TheTypeWrittenFirst(reader, typeToConvert);
         if(WrapsTheItemsOfACollection(reader)) return (TDeclared?)TheCollectionWrapped(ref reader, type, options);
         if(_polymorphism.IsReadStraightPastItsTypeId(options.GetTypeInfo(type))) return (TDeclared?)JsonSerializer.Deserialize(ref reader, type, options);

         var properties = JsonNode.Parse(ref reader)!.AsObject();
         properties.Remove(TypeIdPropertyName);
         return (TDeclared?)properties.Deserialize(type, options);
      }

      ///<summary>Whether the collection ahead of the reader was written with no <c>$type</c>: as a JSON array, or as an object whose first member<br/>
      /// isn't a <c>$type</c>, as a dictionary is.</summary>
      static bool HasNoTypeId(Utf8JsonReader aheadOfTheReader) =>
         aheadOfTheReader.TokenType == JsonTokenType.StartArray
      || aheadOfTheReader.TokenType == JsonTokenType.StartObject && !(aheadOfTheReader.Read() && aheadOfTheReader.TokenType == JsonTokenType.PropertyName && aheadOfTheReader.ValueTextEquals(TypeIdPropertyName));

      Type TheTypeWrittenFirst(Utf8JsonReader aheadOfTheReader, Type typeToConvert)
      {
         var hasItsTypeIdFirst = aheadOfTheReader.TokenType == JsonTokenType.StartObject
                              && aheadOfTheReader.Read() && aheadOfTheReader.TokenType == JsonTokenType.PropertyName && aheadOfTheReader.ValueTextEquals(TypeIdPropertyName)
                              && aheadOfTheReader.Read() && aheadOfTheReader.TokenType == JsonTokenType.String;
         State.Assert(hasItsTypeIdFirst, $"A {typeToConvert.FullName} can't be read without the {TypeIdPropertyName} of its own type as its first member.");
         //refactor: A stored $type the type map can't resolve, such as a GUID no longer mapped, fails here with the type map's message alone,
         //   naming no member. Throwing its refusal again as a RefusedValue, as TheTypeIdOf does at write, would have the message name the path.
         return _typeMap.GetId(aheadOfTheReader.GetString()!).Type;
      }

      ///<summary>Whether the member after the <c>$type</c> is the items of a collection, which <see cref="WriteWithItsTypeId"/> wrapped beside it.</summary>
      static bool WrapsTheItemsOfACollection(Utf8JsonReader aheadOfTheReader)
      {
         aheadOfTheReader.Read();
         aheadOfTheReader.Read();
         return aheadOfTheReader.Read()
             && aheadOfTheReader.TokenType == JsonTokenType.PropertyName
             && aheadOfTheReader.ValueTextEquals(ItemsPropertyName);
      }

      ///<summary>Reads the collection whose items <see cref="WriteWithItsTypeId"/> wrapped beside its <c>$type</c>, as <paramref name="type"/>, leaving<br/>
      /// <paramref name="reader"/> at the end of the object that wraps it.</summary>
      static object? TheCollectionWrapped(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
      {
         reader.Read();
         reader.Read();
         reader.Read();
         reader.Read();
         var value = JsonSerializer.Deserialize(ref reader, type, options);
         reader.Read();
         var following = reader.TokenType;
         State.Assert(following == JsonTokenType.EndObject, $"A {type.FullName} wrapped beside its {TypeIdPropertyName} is followed by a {following}, where the object that wraps it should end.");
         return value;
      }
   }
}
