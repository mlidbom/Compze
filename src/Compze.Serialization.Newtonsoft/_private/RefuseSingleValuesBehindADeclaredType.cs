using System.Collections;
using Compze.Abstractions.Serialization._internal;
using Compze.Contracts;
using Newtonsoft.Json.Serialization;
using static Compze.Contracts.Contract;
using JsonConverterAttribute = Newtonsoft.Json.JsonConverterAttribute;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Refuses, when it would be written, a value written as a single value, behind a member declared as <see cref="object"/>, an<br/>
/// interface or an abstract class, or as a collection or a dictionary of them: as <see cref="SingleValuesBehindADeclaredType"/> says why.</summary>
///<remarks>Newtonsoft writes such a value with no <c>$type</c>, so it would be stored, and fail when read, or be read back as another type:<br/>
/// an <see cref="int"/> behind <see cref="object"/> as a <see cref="long"/>. So each such member's <see cref="JsonProperty.ShouldSerialize"/><br/>
/// first looks at what the member holds. A collection of collections of them isn't looked at.</remarks>
class RefuseSingleValuesBehindADeclaredType(IContractResolver resolver) : IJsonContractModifier
{
   readonly IContractResolver _resolver = resolver;

   public void ModifyContract(JsonContract contract)
   {
      if(contract is not JsonObjectContract objectContract) return;

      foreach(var property in objectContract.Properties.Where(it => it is { Ignored: false, Readable: true, PropertyType: not null, ValueProvider: not null }))
      {
         if(ValuesBehindADeclaredTypeIn(property.PropertyType!) is not var (declaredType, valuesHeld)) continue;

         var valueProvider = property.ValueProvider!;
         var shouldSerialize = property.ShouldSerialize;
         property.ShouldSerialize = target =>
         {
            if(shouldSerialize != null && !shouldSerialize(target)) return false;
            foreach(var value in valuesHeld(valueProvider.GetValue(target)))
               State.Assert(value == null || !IsWrittenAsASingleValue(value.GetType()), () => SingleValuesBehindADeclaredType.WhyOneCantBeWrittenAs(value!.GetType(), declaredType));
            return true;
         };
      }
   }

   ///<summary>The declared type that a member of <paramref name="memberType"/> holds values behind, and how to get them from what the member<br/>
   /// holds: itself, a collection's items or a dictionary's values. Null if it holds none.</summary>
   static (Type DeclaredType, Func<object?, IEnumerable<object?>> ValuesHeld)? ValuesBehindADeclaredTypeIn(Type memberType)
   {
      if(IsADeclaredTypeOfOtherTypes(memberType)) return (memberType, held => [held]);
      if(TheValueTypeOfADictionary(memberType) is {} dictionaryValueType && IsADeclaredTypeOfOtherTypes(dictionaryValueType))
         return (dictionaryValueType, held => held is IDictionary dictionary ? dictionary.Values.Cast<object?>() : []);
      if(TheItemTypeOfACollection(memberType) is {} itemType && IsADeclaredTypeOfOtherTypes(itemType))
         return (itemType, held => held is IEnumerable items ? items.Cast<object?>() : []);
      return null;
   }

   static bool IsADeclaredTypeOfOtherTypes(Type type) =>
      type == typeof(object) || type is { IsInterface: true } or { IsAbstract: true, IsValueType: false } && !IsACollection(type);

   static bool IsACollection(Type type) => type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);

   static Type? TheValueTypeOfADictionary(Type type) => TheGenericInterface(type, typeof(IDictionary<,>))?.GetGenericArguments()[1]
                                                      ?? TheGenericInterface(type, typeof(IReadOnlyDictionary<,>))?.GetGenericArguments()[1];

   static Type? TheItemTypeOfACollection(Type type) => TheGenericInterface(type, typeof(IEnumerable<>))?.GetGenericArguments()[0];

   static Type? TheGenericInterface(Type type, Type genericDefinition) =>
      type.IsGenericType && type.GetGenericTypeDefinition() == genericDefinition
         ? type
         : type.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == genericDefinition);

   ///<summary>Whether Newtonsoft writes a value of <paramref name="type"/> as a single value: one of the types it writes as a JSON primitive,<br/>
   /// one of Compze's ids, or a type with a converter of its own.</summary>
   bool IsWrittenAsASingleValue(Type type) =>
      type.IsPrimitive || _resolver.ResolveContract(type) is JsonPrimitiveContract || CompzesIdType.Of(type) != null || type.IsDefined(typeof(JsonConverterAttribute), inherit: true);
}
