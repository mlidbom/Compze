using System.Text;
using System.Text.Json;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>Inserts and removes the first member of a JSON object, in its UTF-8 text, leaving the text of its other members as it is.</summary>
static class Utf8JsonObject
{
   const byte Start = (byte)'{';
   const byte End = (byte)'}';
   const byte MemberSeparator = (byte)',';

   ///<summary>Whether <paramref name="json"/>, as a serializer writes it, with no whitespace before the value or in an empty object, is an<br/>
   /// object with members.</summary>
   internal static bool HasMembers(ReadOnlySpan<byte> json) => json is [Start, not End, ..];

   ///<summary><paramref name="json"/>, an object with members, with <paramref name="member"/>, such as <c>"name": 1</c>, inserted before them,<br/>
   /// indented as they are.</summary>
   internal static byte[] InsertFirstMember(ReadOnlySpan<byte> json, string member)
   {
      var members = json[1..];
      var indentation = members[..members.IndexOfAnyExcept(" \n"u8)];
      return [Start, ..indentation, ..Encoding.UTF8.GetBytes(member), MemberSeparator, ..members];
   }

   ///<summary><paramref name="json"/>, an object with members, without the first of them. Throws a <see cref="JsonException"/> unless the object<br/>
   /// ends after that member, or goes on with a comma and another member.</summary>
   internal static byte[] RemoveFirstMember(ReadOnlySpan<byte> json)
   {
      var reader = new Utf8JsonReader(json);
      ReadFirstMember(ref reader);
      var afterFirstMember = json[(int)reader.BytesConsumed..];
      var otherMembers = HasAnotherMember(ref reader) ? afterFirstMember[(afterFirstMember.IndexOf(MemberSeparator) + 1)..] : afterFirstMember;
      return [Start, ..otherMembers];

      static void ReadFirstMember(ref Utf8JsonReader reader)
      {
         reader.Read(); //The start of the object.
         reader.Read(); //The member's name.
         reader.Skip(); //The member's value.
      }

      static bool HasAnotherMember(ref Utf8JsonReader reader) => reader.Read() && reader.TokenType == JsonTokenType.PropertyName;
   }
}
