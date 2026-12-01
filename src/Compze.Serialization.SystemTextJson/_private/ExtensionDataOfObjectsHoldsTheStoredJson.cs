using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Has a type's own extension data, the dictionary System.Text.Json puts each stored member the type has no member for in, hold each<br/>
/// such member as the <see cref="JsonElement"/> it was stored as, and write it back as it was, when the dictionary is declared as one of<br/>
/// <see cref="object"/>s. That is the declaration Newtonsoft can use too, so a type with extension data for both serializers has it.</summary>
///<remarks>System.Text.Json reads and writes the values of such a dictionary as values behind <see cref="object"/>, which Compze's serializer<br/>
/// writes with their <c>$type</c>, and reads only from one. A stored member the type has no member for has none: it is the stored JSON itself.<br/>
/// So System.Text.Json is given, in place of the dictionary, a view of it whose values are <see cref="JsonElement"/>s, which it reads and<br/>
/// writes as JSON.</remarks>
static class ExtensionDataOfObjectsHoldsTheStoredJson
{
   internal static void Modify(JsonTypeInfo typeInfo)
   {
      if(typeInfo.Kind != JsonTypeInfoKind.Object) return;
      var index = typeInfo.Properties.ToList().FindIndex(it => it.IsExtensionData);
      if(index < 0 || typeInfo.Properties[index] is not { Get: {} getTheDictionary } extensionData || !HoldsObjects(extensionData.PropertyType)) return;

      var view = typeInfo.CreateJsonPropertyInfo(typeof(StoredMembersAsJson), extensionData.Name);
      view.IsExtensionData = true;
      view.Get = owner => getTheDictionary(owner) is IDictionary<string, object?> dictionary ? StoredMembersAsJson.Of(dictionary, typeInfo.Options) : null;
      view.Set = (owner, read) => ((StoredMembersAsJson)read!).CopyInto(TheDictionaryOf(owner));
      typeInfo.Properties[index] = view;

      IDictionary<string, object?> TheDictionaryOf(object owner)
      {
         if(getTheDictionary(owner) is IDictionary<string, object?> dictionary) return dictionary;
         State.Assert(extensionData.Set != null, () => $"{typeInfo.Type.FullName}'s extension data {extensionData.Name} is null, and has no setter to be given a dictionary with.");
         var created = (IDictionary<string, object?>)(extensionData.PropertyType.IsInterface ? new Dictionary<string, object?>() : Activator.CreateInstance(extensionData.PropertyType)!);
         extensionData.Set!(owner, created);
         return created;
      }
   }

   static bool HoldsObjects(Type dictionaryType) => typeof(IDictionary<string, object?>).IsAssignableFrom(dictionaryType);

   ///<summary>The stored members a type has no member for, as the <see cref="JsonElement"/>s they were stored as: either a view of the<br/>
   /// type's own dictionary of them, which each member System.Text.Json reads goes into too, or, for an object System.Text.Json reads through its<br/>
   /// constructor, a dictionary of its own, which is copied into the type's own once the object is built.</summary>
   ///<remarks>It is a dictionary of <see cref="JsonElement"/>s and not of <see cref="object"/>s, so System.Text.Json reads and writes its values<br/>
   /// as JSON.</remarks>
   sealed class StoredMembersAsJson : Dictionary<string, JsonElement>, IDictionary<string, JsonElement>
   {
      IDictionary<string, object?>? _theTypesOwn;

      internal static StoredMembersAsJson Of(IDictionary<string, object?> theTypesOwn, JsonSerializerOptions options)
      {
         var view = new StoredMembersAsJson { _theTypesOwn = theTypesOwn };
         foreach(var (member, value) in theTypesOwn) view.Add(member, AsJson(value, options));
         return view;
      }

      internal void CopyInto(IDictionary<string, object?> theTypesOwn)
      {
         foreach(var (member, value) in this) theTypesOwn[member] = value;
      }

      JsonElement IDictionary<string, JsonElement>.this[string member] { get => this[member]; set => this[member] = TheTypesOwnToo(member, value); }

      void IDictionary<string, JsonElement>.Add(string member, JsonElement value) => Add(member, TheTypesOwnToo(member, value));

      JsonElement TheTypesOwnToo(string member, JsonElement value)
      {
         _theTypesOwn?[member] = value;
         return value;
      }

      ///<summary>A value of the type's own dictionary as JSON: a stored member's as it was read, and one the type put there itself as<br/>
      /// System.Text.Json writes its type.</summary>
      static JsonElement AsJson(object? value, JsonSerializerOptions options) =>
         value as JsonElement? ?? (value == null ? JsonSerializer.SerializeToElement<object?>(null, options) : JsonSerializer.SerializeToElement(value, value.GetType(), options));
   }
}
