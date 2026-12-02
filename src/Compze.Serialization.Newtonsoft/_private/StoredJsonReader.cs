using System.IO;
using Newtonsoft.Json;

namespace Compze.Serialization.Newtonsoft._private;

///<summary>A <see cref="JsonTextReader"/> that can also hand a converter the original JSON of its current value.
/// A converter reading a JSON value from that text keeps its number precision and its date strings' exact spelling.</summary>
sealed class StoredJsonReader(string json) : JsonTextReader(new StringReader(json))
{
   readonly string _json = json;
   int _line = 1;
   int _startOfLine;
   int _beforeToken;

   public override bool Read()
   {
      _beforeToken = PositionInText();
      try
      {
         return base.Read();
      }
      catch(JsonReaderException tooLarge) when(TokenType == JsonToken.Undefined && IsUnrepresentableInteger(TextOfValueFrom(_beforeToken)))
      {
         // JsonTextReader has consumed the integer. A JSON converter can use its text. A consumer of its CLR value gets the original failure.
         SetToken(JsonToken.Integer, tooLarge, updateIndex: false);
         return true;
      }
   }

   public override object? Value => base.Value is JsonReaderException tooLarge ? throw tooLarge : base.Value;

   static bool IsUnrepresentableInteger(ReadOnlySpan<char> text)
   {
      if(text is ['-', ..]) text = text[1..];
      return text is [>= '1' and <= '9', ..] && !text.ContainsAnyExceptInRange('0', '9');
   }

   ///<summary>The original JSON of the current value, leaving the reader on its last token.</summary>
   internal ReadOnlySpan<char> ReadStoredValue()
   {
      var beforeValue = _beforeToken;
      Skip();
      return TextOfValueFrom(beforeValue);
   }

   ReadOnlySpan<char> TextOfValueFrom(int position)
   {
      var text = _json.AsSpan(position, PositionInText() - position).TrimStart();
      return text is [',', ..] ? text[1..].TrimStart() : text;
   }

   ///<summary>The absolute position just past the token, from the line and column Newtonsoft exposes.
   /// Each line ending is visited at most once.</summary>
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
