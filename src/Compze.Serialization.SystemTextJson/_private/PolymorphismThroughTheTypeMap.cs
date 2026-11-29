using System.Collections;
using System.Reflection;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.TypeIdentifiers;
using Compze.TypeIdentifiers._internal;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Writes a value of a type derived from the class a member, an item or a root declares with a <c>$type</c> holding the<br/>
/// <see cref="TypeId"/> the <see cref="ITypeMap"/> gives its type, never its .NET name, and reads it back as that type: so that a consumer<br/>
/// can rename its types freely, as Compze's Newtonsoft serializer lets it. For a class that has instances of its own; a declared interface<br/>
/// or abstract class is <see cref="PolymorphismOfInterfacesAndAbstractClasses"/>'s.</summary>
///<remarks>System.Text.Json's polymorphism needs every derived type of a declared type listed when it makes the declared type's contract,<br/>
/// so each declared class gets every mapped type assignable to it. A derived type the type map composes an id for on demand, such as a<br/>
/// constructed generic type, isn't listed, and writing one behind a declaration of another class fails, as does a member declared<br/>
/// <see cref="object"/>, which System.Text.Json has no polymorphism for at all.</remarks>
sealed class PolymorphismThroughTheTypeMap
{
   const string TypeIdPropertyName = "$type";

   readonly ITypeMap _typeMap;
   readonly Type[] _typesThatCanBeWrittenWithTheirTypeId;

   internal PolymorphismThroughTheTypeMap(ITypeMap typeMap)
   {
      _typeMap = typeMap;
      var listing = typeMap as ITypeMapListingItsMappedTypes;
      State.Assert(listing != null, () => $"The type map, a {typeMap.GetType().FullName}, can't list the types it maps, which System.Text.Json's polymorphism needs.");
      _typesThatCanBeWrittenWithTheirTypeId = listing!.TypesMappedToAGuidOfTheirOwn.Where(CanBeWrittenWithItsTypeId).ToArray();
   }

   internal void Modify(JsonTypeInfo typeInfo)
   {
      if(!CanBeDeclaredForValuesOfOtherTypes(typeInfo)) return;

      var derivedTypes = _typesThatCanBeWrittenWithTheirTypeId.Where(it => it != typeInfo.Type && typeInfo.Type.IsAssignableFrom(it)).ToArray();
      if(derivedTypes.Length == 0) return;

      typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
                                     {
                                        TypeDiscriminatorPropertyName = TypeIdPropertyName,
                                        UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization
                                     };
      foreach(var derivedType in derivedTypes)
         typeInfo.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(derivedType, _typeMap.GetId(derivedType).CanonicalString));
   }

   static bool CanBeDeclaredForValuesOfOtherTypes(JsonTypeInfo typeInfo) =>
      typeInfo is { Kind: JsonTypeInfoKind.Object, Type: { IsSealed: false, IsValueType: false, IsInterface: false, IsAbstract: false } } && typeInfo.Type != typeof(object);

   ///<summary>Whether a value of <paramref name="type"/> can be written as an object with a <c>$type</c>: a type that has instances of its<br/>
   /// own, and that System.Text.Json writes as an object, not as a collection, nor through a converter, as Compze's ids are.</summary>
   static bool CanBeWrittenWithItsTypeId(Type type) =>
      type is { IsAbstract: false, IsInterface: false, ContainsGenericParameters: false }
   && !type.IsDefined(typeof(JsonConverterAttribute), inherit: false)
   && !EntityIds.CanConvert(type)
   && !IsACollection(type);

   static readonly EntityIdJsonConverter EntityIds = new();

   static bool IsACollection(Type type) => type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);
}
