using System.Text.Json.Nodes;

namespace Compze.Serialization.SystemTextJson.Testing._private;

///<summary>The shape of stored JSON: the paths of the members that hold a value, nested as they are, with the type ids of the values that<br/>
/// have one. Two values of a type share a shape when the same members of each hold a value, of the same types: a sample of one then guards<br/>
/// every member the other has.</summary>
///<remarks>A member holding null guards nothing, as reading a sample that lacks it gives the same: it isn't part of the shape. Nor are<br/>
/// the values members hold, nor the number of items in an array, whose items are one item's shape.</remarks>
static class StoredShape
{
   const string TypeIdPropertyName = "$type";

   ///<summary>The shape of <paramref name="json"/>: a line for each path.</summary>
   internal static string Of(string json)
   {
      var paths = new SortedSet<string>(StringComparer.Ordinal);
      CollectThePathsIn(JsonNode.Parse(json), "", paths);
      return string.Join("\n", paths);
   }

   static void CollectThePathsIn(JsonNode? json, string path, SortedSet<string> paths)
   {
      switch(json)
      {
         case JsonObject members:
            foreach(var (member, value) in members)
            {
               if(value is null) continue;
               if(member == TypeIdPropertyName)
               {
                  paths.Add($"{path}{TypeIdPropertyName}={value.ToJsonString()}");
                  continue;
               }

               var memberPath = $"{path}/{member}";
               paths.Add(memberPath);
               CollectThePathsIn(value, memberPath, paths);
            }

            break;
         case JsonArray items:
            foreach(var item in items) CollectThePathsIn(item, $"{path}[]", paths);
            break;
      }
   }
}
