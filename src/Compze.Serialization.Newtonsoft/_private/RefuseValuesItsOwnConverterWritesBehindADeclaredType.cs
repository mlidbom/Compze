using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using Compze.Abstractions.Serialization._internal;
using Compze.Contracts;
using Newtonsoft.Json.Serialization;
using static Compze.Contracts.Contract;
using JsonConverterAttribute = Newtonsoft.Json.JsonConverterAttribute;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>Refuses, when it would be written, a value that a converter of its own writes, behind a member declared as an interface or an<br/>
/// abstract class, or as a collection or a dictionary of them: as <see cref="ValuesItsOwnConverterWrites"/> says why.</summary>
///<remarks>Newtonsoft hands such a value to its converter, which writes no <c>$type</c>, so it would be stored and fail only when read. So<br/>
/// each such member's <see cref="JsonProperty.ShouldSerialize"/> first looks at what the member holds. A collection of collections of them,<br/>
/// and a member declared as <see cref="object"/>, aren't looked at.</remarks>
class RefuseValuesItsOwnConverterWritesBehindADeclaredType : IJsonContractModifier
{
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
               State.Assert(value == null || !HasAConverterOfItsOwn(value.GetType()), () => ValuesItsOwnConverterWrites.WhyOneCantBeWrittenAs(value!.GetType(), declaredType));
            return true;
         };
      }
   }

   ///<summary>The interface or abstract class that a member of <paramref name="memberType"/> holds values behind, and how to get them from<br/>
   /// what the member holds: itself, a collection's items or a dictionary's values. Null if it holds none.</summary>
   static (Type DeclaredType, Func<object?, IEnumerable<object?>> ValuesHeld)? ValuesBehindADeclaredTypeIn(Type memberType)
   {
      if(IsADeclaredTypeOfOtherTypes(memberType)) return (memberType, held => [held]);
      if(TheValueTypeOfADictionary(memberType) is {} dictionaryValueType && IsADeclaredTypeOfOtherTypes(dictionaryValueType))
         return (dictionaryValueType, held => held is IDictionary dictionary ? dictionary.Values.Cast<object?>() : []);
      if(TheItemTypeOfACollection(memberType) is {} itemType && IsADeclaredTypeOfOtherTypes(itemType))
         return (itemType, held => held is IEnumerable items ? items.Cast<object?>() : []);
      return null;
   }

   static bool IsADeclaredTypeOfOtherTypes(Type type) => type is { IsInterface: true } or { IsAbstract: true, IsValueType: false } && !IsACollection(type);

   static bool IsACollection(Type type) => type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type);

   static Type? TheValueTypeOfADictionary(Type type) => TheGenericInterface(type, typeof(IDictionary<,>))?.GetGenericArguments()[1]
                                                      ?? TheGenericInterface(type, typeof(IReadOnlyDictionary<,>))?.GetGenericArguments()[1];

   static Type? TheItemTypeOfACollection(Type type) => TheGenericInterface(type, typeof(IEnumerable<>))?.GetGenericArguments()[0];

   static Type? TheGenericInterface(Type type, Type genericDefinition) =>
      type.IsGenericType && type.GetGenericTypeDefinition() == genericDefinition
         ? type
         : type.GetInterfaces().FirstOrDefault(it => it.IsGenericType && it.GetGenericTypeDefinition() == genericDefinition);

   static readonly ConcurrentDictionary<Type, bool> TypesWithAConverterOfTheirOwn = new();

   static bool HasAConverterOfItsOwn(Type type) => TypesWithAConverterOfTheirOwn.GetOrAdd(type, it => it.GetCustomAttribute<JsonConverterAttribute>(inherit: true) != null);
}
