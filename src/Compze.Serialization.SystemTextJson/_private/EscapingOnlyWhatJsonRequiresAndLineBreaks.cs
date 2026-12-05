using System.Buffers;
using System.Text.Encodings.Web;

namespace Compze.Serialization.SystemTextJson._private;

///<summary>Escapes in text only what JSON requires, control characters, the quote and the backslash, and the three line separators<br/>
/// outside them, U+0085, U+2028 and U+2029, which would otherwise break a line unseen. Everything else is written as it is, so that<br/>
/// stored files read and diff as text, Japanese included.</summary>
///<remarks>System.Text.Json's most lenient encoder, <see cref="JavaScriptEncoder.UnsafeRelaxedJsonEscaping"/>, still escapes every space<br/>
/// separator, such as U+3000 IDEOGRAPHIC SPACE and U+00A0 NO-BREAK SPACE, and every character outside the Basic Multilingual Plane,<br/>
/// such as the rarer kanji.</remarks>
sealed unsafe class EscapingOnlyWhatJsonRequiresAndLineBreaks : JavaScriptEncoder
{
   internal static readonly EscapingOnlyWhatJsonRequiresAndLineBreaks Instance = new();

   EscapingOnlyWhatJsonRequiresAndLineBreaks() {}

   ///<summary>The longest escape, <c>\uXXXX</c>.</summary>
   public override int MaxOutputCharactersPerInputCharacter => 6;

   const char NextLine = (char)0x85;
   const char LineSeparator = (char)0x2028;
   const char ParagraphSeparator = (char)0x2029;

   static readonly SearchValues<char> CharactersEscaped = SearchValues.Create([..Enumerable.Range(0, 0x20).Select(it => (char)it), '"', '\\', NextLine, LineSeparator, ParagraphSeparator]);

   ///<summary>The bytes that begin a character's UTF-8 that may be escaped: control characters, the quote, the backslash, and the first byte of<br/>
   /// <see cref="NextLine"/>'s two and of <see cref="LineSeparator"/>'s and <see cref="ParagraphSeparator"/>'s three.</summary>
   static readonly SearchValues<byte> BytesBeginningAnEscapedCharacter = SearchValues.Create([..Enumerable.Range(0, 0x20).Select(it => (byte)it), (byte)'"', (byte)'\\', (byte)0xC2, (byte)0xE2]);

   public override bool WillEncode(int unicodeScalar) =>
      unicodeScalar is < 0x20 or '"' or '\\' or NextLine or LineSeparator or ParagraphSeparator;

   ///<remarks>A vectorized search, as the BCL's own encoders do: checking each character in turn made writing JAStudio-shaped snapshots about<br/>
   /// 5% slower (SnapshotSerializerAloneBenchmarks on threadripper, 2026-11-30).</remarks>
   public override int FindFirstCharacterToEncode(char* text, int textLength) => new ReadOnlySpan<char>(text, textLength).IndexOfAny(CharactersEscaped);

   public override int FindFirstCharacterToEncodeUtf8(ReadOnlySpan<byte> utf8Text)
   {
      for(var searchedUpTo = 0;;)
      {
         var found = utf8Text[searchedUpTo..].IndexOfAny(BytesBeginningAnEscapedCharacter);
         if(found < 0) return -1;

         var index = searchedUpTo + found;
         if(BeginsAnEscapedCharacter(utf8Text[index..])) return index;
         searchedUpTo = index + 1;
      }

      static bool BeginsAnEscapedCharacter(ReadOnlySpan<byte> utf8) => utf8 switch
      {
         [< 0x20 or (byte)'"' or (byte)'\\', ..] => true,
         [0xC2, 0x85, ..] => true,
         [0xE2, 0x80, 0xA8 or 0xA9, ..] => true,
         _ => false
      };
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
