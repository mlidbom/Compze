using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using Compze.Abstractions.Serialization;

namespace Compze.Serialization.SystemTextJson._internal;

///<summary>What JSON written again, from what was read of stored JSON, has lost of it: each member the stored JSON holds with a value that<br/>
/// the rewritten JSON doesn't hold with an equal value, nested members and the items of arrays included.</summary>
///<remarks>No loss: member order and formatting; members stored as null; members only the rewritten JSON holds; and members the type of<br/>
/// their object names as removed with <see cref="RemovedMembersAttribute"/>, which the reader skips on purpose. Items of arrays are<br/>
/// compared in order, numbers by their value, and the <c>$type</c>s by the types they resolve to, so that a retired type id and the id of the<br/>
/// type it is read as are the same.</remarks>
sealed class LossesOfAReadBack
{
   static readonly JsonSerializerOptions ReadableInMessages = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

   readonly TypesInStoredJson _types;

   internal LossesOfAReadBack(TypesInStoredJson types) => _types = types;

   ///<summary>A line for each member of <paramref name="stored"/>, JSON of a <paramref name="type"/>, that <paramref name="rewritten"/> lost.</summary>
   internal IReadOnlyList<string> Between(Type type, string stored, string rewritten)
   {
      var losses = new List<string>();
      Compare(type, JsonNode.Parse(stored), JsonNode.Parse(rewritten), path: "", losses);
      return losses;
   }

   void Compare(Type declared, JsonNode? stored, JsonNode? rewritten, string path, List<string> losses)
   {
      switch(stored)
      {
         case null:
            return;
         case JsonObject storedObject:
            CompareObjects(declared, storedObject, rewritten, path, losses);
            return;
         case JsonArray storedArray:
            CompareArrays(_types.ItemTypeOf(declared), storedArray, rewritten, path, losses);
            return;
         default:
            if(!SameValue(stored.AsValue(), rewritten)) losses.Add(Lost(path, stored, rewritten));
            return;
      }
   }

   void CompareObjects(Type declared, JsonObject stored, JsonNode? rewritten, string path, List<string> losses)
   {
      if(rewritten is not JsonObject rewrittenObject)
      {
         losses.Add(Lost(path, stored, rewritten));
         return;
      }

      var type = _types.TypeOf(stored, declared);
      if(type != _types.TypeOf(rewrittenObject, declared))
         losses.Add($"{PathOf(path, TypesInStoredJson.TypeIdPropertyName)}: stored as a {type.FullName}, read back as a {_types.TypeOf(rewrittenObject, declared).FullName}");

      var removed = _types.KindOf(type) == JsonTypeInfoKind.Object ? RemovedMembersAttribute.NamesRemovedFrom(type) : new HashSet<string>();
      foreach(var (member, value) in stored)
      {
         if(value is null || member == TypesInStoredJson.TypeIdPropertyName || removed.Contains(member)) continue;

         var memberPath = PathOf(path, member);
         if(!rewrittenObject.TryGetPropertyValue(member, out var rewrittenValue)) losses.Add(Lost(memberPath, value, rewritten: null));
         else Compare(_types.TypeOfMember(type, member), value, rewrittenValue, memberPath, losses);
      }
   }

   void CompareArrays(Type itemType, JsonArray stored, JsonNode? rewritten, string path, List<string> losses)
   {
      if(rewritten is not JsonArray rewrittenArray || rewrittenArray.Count != stored.Count)
      {
         losses.Add(Lost(path, stored, rewritten));
         return;
      }

      for(var index = 0; index < stored.Count; index++)
         Compare(itemType, stored[index], rewrittenArray[index], $"{path}[{index}]", losses);
   }

   static bool SameValue(JsonValue stored, JsonNode? rewritten) =>
      rewritten is JsonValue rewrittenValue
   && stored.GetValueKind() == rewrittenValue.GetValueKind()
   && stored.GetValueKind() switch
      {
         JsonValueKind.Number => SameNumber(stored.ToJsonString(), rewrittenValue.ToJsonString()),
         JsonValueKind.String => stored.GetValue<string>() == rewrittenValue.GetValue<string>(),
         _ => stored.ToJsonString() == rewrittenValue.ToJsonString()
      };

   static bool SameNumber(string stored, string rewritten) =>
      decimal.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var storedDecimal)
   && decimal.TryParse(rewritten, NumberStyles.Float, CultureInfo.InvariantCulture, out var rewrittenDecimal)
         ? storedDecimal == rewrittenDecimal
         : double.Parse(stored, CultureInfo.InvariantCulture).Equals(double.Parse(rewritten, CultureInfo.InvariantCulture));

   static string PathOf(string path, string member) => path.Length == 0 ? member : $"{path}.{member}";

   static string Lost(string path, JsonNode stored, JsonNode? rewritten) =>
      $"{(path.Length == 0 ? "the whole value" : path)}: stored {stored.ToJsonString(ReadableInMessages)}, read back {(rewritten is null ? "nothing" : rewritten.ToJsonString(ReadableInMessages))}";
}
