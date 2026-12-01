using System.IO;
using System.Text.Json.Nodes;
using Newtonsoft.Json;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>A <see cref="JsonTextReader"/> that can also read a <see cref="JsonObject"/> from the original text. Reading it from<br/>
/// Newtonsoft's tokens would turn date-looking strings into dates and round fractional numbers to doubles.</summary>
sealed class StoredJsonReader(string json) : JsonTextReader(new StringReader(json))
{
   readonly string _json = json;
   int _line = 1;
   int _startOfLine;

   internal JsonObject ReadJsonObject()
   {
      var start = PositionInText() - 1; // The reader has consumed the opening brace.
      var depth = Depth;
      do
      {
         // Newtonsoft limits integers it materializes to 380 digits. A number inside a JsonObject is JSON text of any length.
         var next = _json.AsSpan(PositionInText()).TrimStart();
         if(next is [',', ..]) next = next[1..].TrimStart();
         if(next is ['-' or >= '0' and <= '9', ..]) ReadAsString();
         else if(!Read()) throw new JsonReaderException("Unexpected end of a stored JSON object.");
      } while(Depth != depth || TokenType != JsonToken.EndObject);

      return JsonNode.Parse(_json[start..PositionInText()])!.AsObject();
   }

   ///<summary>The original JSON string of a token Newtonsoft has already interpreted as a date. Its UTC offset and fractional<br/>
   /// seconds can be part of an enum member's spelling. An ISO date contains no quote of its own.</summary>
   internal string DateTokenAsJsonString()
   {
      var end = PositionInText();
      var start = _json.AsSpan(0, end - 1).LastIndexOf(_json[end - 1]);
      return _json[start..end];
   }

   ///<summary>The position just past the token, from the line and column Newtonsoft exposes. Each line ending is visited at most once,<br/>
   /// however many <see cref="JsonObject"/>s the document holds.</summary>
   int PositionInText()
   {
      while(_line < LineNumber)
      {
         _startOfLine += _json.AsSpan(_startOfLine).IndexOfAny('\r', '\n') + 1;
         if(_json[_startOfLine - 1] == '\r' && _startOfLine < _json.Length && _json[_startOfLine] == '\n') _startOfLine++;
         _line++;
      }

      return _startOfLine + LinePosition;
   }
}
