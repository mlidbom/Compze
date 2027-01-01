using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>What a taggregate's file holds: the JSON of the taggregate's snapshot, with the taggregate's <see cref="ITaggregate.Version"/> as<br/>
/// its first member, <c>"$version"</c>.</summary>
///<remarks>The <c>$</c> keeps the member apart from the members of the consumer's snapshot type, as it does for the serializer's <c>$type</c>.<br/>
/// The version comes first, so that a load finds it without searching the JSON.</remarks>
///<remarks>A file without a version, such as one written before the files held it, holds a taggregate at <see cref="InitialVersion"/>.</remarks>
sealed class TaggregateFileContent
{
   ///<summary>The version of a taggregate that has published one tevent, the one that created it.</summary>
   const int InitialVersion = 1;

   const string VersionMember = "$version";

   ///<summary>The content that holds <paramref name="snapshotJson"/>, a JSON object in UTF-8, of a taggregate at <paramref name="version"/>.</summary>
   internal TaggregateFileContent(int version, ReadOnlyMemory<byte> snapshotJson)
   {
      Version = version;
      SnapshotJson = snapshotJson;
   }

   internal int Version { get; }

   ///<summary>The snapshot's JSON, in UTF-8 without a byte order mark, as the serializer of snapshots writes it: without the version.</summary>
   internal ReadOnlyMemory<byte> SnapshotJson { get; }

   ///<summary>Whether a file can hold <paramref name="snapshotJson"/>: the version is a member before the snapshot's own, so the snapshot must be<br/>
   /// an object with members.</summary>
   internal static bool CanHold(ReadOnlySpan<byte> snapshotJson) => Utf8JsonObject.HasMembers(snapshotJson);

   ///<summary>The content of a file whose bytes are <paramref name="bytes"/>, past the optional byte order mark an editor may have written.</summary>
   internal static TaggregateFileContent Parse(byte[] bytes)
   {
      var json = SkipByteOrderMark(bytes);
      return FindVersion(json.Span) is {} version
                ? new TaggregateFileContent(version, Utf8JsonObject.RemoveFirstMember(json.Span))
                : new TaggregateFileContent(InitialVersion, json);
   }

   static ReadOnlyMemory<byte> SkipByteOrderMark(byte[] bytes) => bytes.AsMemory(bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble.Length : 0);

   ///<summary>The version that <paramref name="json"/>, a file's JSON, has as its first member. Null if it has none there.</summary>
   static int? FindVersion(ReadOnlySpan<byte> json)
   {
      var reader = new Utf8JsonReader(json);
      if(!IsVersionFirstMember(ref reader)) return null;

      reader.Read();
      return reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var version)
                ? version
                : throw new InvalidDataException($"The file's \"{VersionMember}\" is not a whole number.");

      static bool IsVersionFirstMember(ref Utf8JsonReader reader) =>
         reader.Read() && reader.TokenType == JsonTokenType.StartObject
                       && reader.Read() && reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals(VersionMember);
   }

   ///<summary>The bytes of the file: the snapshot's JSON, with the version inserted as its first member, indented as its other members are.</summary>
   internal byte[] ToBytes() => Utf8JsonObject.InsertFirstMember(SnapshotJson.Span, string.Create(CultureInfo.InvariantCulture, $"\"{VersionMember}\": {Version}"));
}
