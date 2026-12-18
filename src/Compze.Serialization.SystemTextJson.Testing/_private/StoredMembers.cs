using System.Text.Json.Nodes;

namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>The members of stored JSON, by their paths, nested members and the members of an array's items included: each member written,<br/>
/// and each that holds a value. A sample guards a member only where it holds a value: reading back one that holds none checks nothing of<br/>
/// what the member would hold.</summary>
///<remarks>A member holds no value when it holds null, <see cref="Compze.Abstractions.Option{T}.None"/>, which is Compze's absence of a value,<br/>
/// or an array with no items, whose items' members nothing then guards.</remarks>
sealed class StoredMembers
{
   const string TypeIdPropertyName = "$type";
   readonly HashSet<string> _written = new(StringComparer.Ordinal);
   readonly HashSet<string> _holdingAValue = new(StringComparer.Ordinal);
   readonly Func<string, bool> _isTheTypeIdOfANone;

   StoredMembers(Func<string, bool> isTheTypeIdOfANone) => _isTheTypeIdOfANone = isTheTypeIdOfANone;

   ///<summary>The paths of the members written, such as <c>Lines[].Product</c>.</summary>
   internal IReadOnlySet<string> Written => _written;

   ///<summary>The paths of the members written that hold a value.</summary>
   internal IReadOnlySet<string> HoldingAValue => _holdingAValue;

   ///<summary>The members of <paramref name="json"/>, where <paramref name="isTheTypeIdOfANone"/> tells a <c>$type</c> of an<br/>
   /// <see cref="Compze.Abstractions.Option{T}.None"/>.</summary>
   internal static StoredMembers Of(string json, Func<string, bool> isTheTypeIdOfANone)
   {
      var members = new StoredMembers(isTheTypeIdOfANone);
      members.CollectTheMembersOf(JsonNode.Parse(json), path: "");
      return members;
   }

   void CollectTheMembersOf(JsonNode? json, string path)
   {
      switch(json)
      {
         case JsonObject members:
            foreach(var (member, value) in members)
            {
               if(member == TypeIdPropertyName) continue;

               var memberPath = path.Length == 0 ? member : $"{path}.{member}";
               _written.Add(memberPath);
               if(HoldsAValue(value)) _holdingAValue.Add(memberPath);
               CollectTheMembersOf(value, memberPath);
            }

            break;
         case JsonArray items:
            foreach(var item in items) CollectTheMembersOf(item, $"{path}[]");
            break;
      }
   }

   bool HoldsAValue(JsonNode? value) =>
      value switch
      {
         null => false,
         JsonArray items => items.Count > 0,
         JsonObject members => !(members.Count == 1 && members[TypeIdPropertyName] is JsonValue typeId && _isTheTypeIdOfANone(typeId.GetValue<string>())),
         _ => true
      };
}
