using System.Text.Encodings.Web;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Escapes in text only what Compze's Newtonsoft serializer escapes: what JSON requires, control characters, the quote and the<br/>
/// backslash, and the three line separators Newtonsoft escapes, U+0085, U+2028 and U+2029. Everything else is written as it is, so<br/>
/// that stored files read and diff as text, Japanese included.</summary>
///<remarks>System.Text.Json's most lenient encoder, <see cref="JavaScriptEncoder.UnsafeRelaxedJsonEscaping"/>, still escapes every space<br/>
/// separator, such as U+3000 IDEOGRAPHIC SPACE and U+00A0 NO-BREAK SPACE, and every character outside the Basic Multilingual Plane,<br/>
/// such as the rarer kanji.</remarks>
sealed unsafe class EscapingOnlyWhatNewtonsoftEscapes : JavaScriptEncoder
{
   internal static readonly EscapingOnlyWhatNewtonsoftEscapes Instance = new();

   EscapingOnlyWhatNewtonsoftEscapes() {}

   ///<summary>The longest escape, <c>\uXXXX</c>.</summary>
   public override int MaxOutputCharactersPerInputCharacter => 6;

   public override bool WillEncode(int unicodeScalar) =>
      unicodeScalar is < 0x20 or '"' or '\\' or 0x85 or 0x2028 or 0x2029;

   public override int FindFirstCharacterToEncode(char* text, int textLength)
   {
      for(var index = 0; index < textLength; index++)
         if(WillEncode(text[index])) return index;
      return -1;
   }

   public override bool TryEncodeUnicodeScalar(int unicodeScalar, char* buffer, int bufferLength, out int numberOfCharactersWritten)
   {
      var escaped = unicodeScalar switch
      {
         '"' => "\\\"",
         '\\' => "\\\\",
         '\b' => "\\b",
         '\f' => "\\f",
         '\n' => "\\n",
         '\r' => "\\r",
         '\t' => "\\t",
         _ when WillEncode(unicodeScalar) => $"\\u{unicodeScalar:x4}",
         _ => char.ConvertFromUtf32(unicodeScalar)
      };

      if(escaped.Length > bufferLength)
      {
         numberOfCharactersWritten = 0;
         return false;
      }

      for(var index = 0; index < escaped.Length; index++) buffer[index] = escaped[index];
      numberOfCharactersWritten = escaped.Length;
      return true;
   }
}
