using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions;
using Compze.Serialization.SystemTextJson._internal;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Each member stored JSON holds, of the type it is a member of, wherever that type sits: as a member, in a collection, or behind<br/>
/// an interface. A dictionary's keys are its data, not members.</summary>
sealed class MembersOfStoredJson
{
   readonly TypesInStoredJson _types;

   internal MembersOfStoredJson(TypesInStoredJson types) => _types = types;

   ///<summary>The members of <paramref name="json"/>, stored as a <paramref name="type"/>.</summary>
   internal IReadOnlyList<StoredMember> In(Type type, string json)
   {
      var members = new List<StoredMember>();
      Collect(type, JsonNode.Parse(json), path: "", members);
      return members;
   }

   void Collect(Type declared, JsonNode? json, string path, List<StoredMember> members)
   {
      switch(json)
      {
         case JsonObject value:
            CollectTheMembersOf(_types.TypeOf(value, declared), value, path, members);
            break;
         case JsonArray items:
            var itemType = _types.ItemTypeOf(declared);
            foreach(var item in items) Collect(itemType, item, $"{path}[]", members);
            break;
      }
   }

   void CollectTheMembersOf(Type type, JsonObject value, string path, List<StoredMember> members)
   {
      var kind = _types.KindOf(type);
      foreach(var (member, memberValue) in value)
      {
         if(member == TypesInStoredJson.TypeIdPropertyName) continue;

         var memberType = _types.TypeOfMember(type, member);
         if(kind == JsonTypeInfoKind.Object) members.Add(new StoredMember(type, member, Within(path, member), HoldsAValue(memberValue, memberType)));
         Collect(memberType, memberValue, PathOf(kind, path, member), members);
      }
   }

   ///<summary>Whether <paramref name="value"/>, where a <paramref name="declared"/> is declared, holds a value: not null, not a<br/>
   /// <see cref="Option{T}.None"/>, and not a collection with no items.</summary>
   bool HoldsAValue(JsonNode? value, Type declared) =>
      value switch
      {
         null => false,
         JsonArray items => items.Count > 0,
         JsonObject members when members[TypesInStoredJson.ItemsPropertyName] is JsonArray items => items.Count > 0,
         JsonObject members when _types.TypeIdIn(members) is null && _types.KindOf(declared) == JsonTypeInfoKind.Dictionary => members.Count > 0,
         JsonObject members => !IsANone(members),
         _ => true
      };

   bool IsANone(JsonObject value) =>
      _types.TypeIdIn(value) is { IsGenericType: true } type && type.GetGenericTypeDefinition() == typeof(Option<>.None);

   ///<summary>The path of what <paramref name="member"/> holds, in an object of a <paramref name="kind"/> at <paramref name="path"/>: a<br/>
   /// member's own path, a dictionary's values as its items, and the items a collection's <c>$type</c> is written beside as the collection.</summary>
   static string PathOf(JsonTypeInfoKind kind, string path, string member) =>
      kind switch
      {
         JsonTypeInfoKind.Object => Within(path, member),
         JsonTypeInfoKind.Dictionary => $"{path}[]",
         _ => path
      };

   static string Within(string path, string member) => path.Length == 0 ? member : $"{path}.{member}";
}
