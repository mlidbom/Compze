using System.Text.Json;
using System.Text.Json.Nodes;
using Compze.Abstractions;
using Newtonsoft.Json;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The texts a memory image state store's files hold of the specifications' taggregates: each taggregate's version, and exactly what<br/>
/// Compze's serializer of snapshots writes, and what another program might write of the same state, and the snapshots a text holds.<br/>
/// Written out here, so that a specification verifies the stored format. Newtonsoft's <c>JsonConvert.ToString</c> writes each text as<br/>
/// Compze's serializer escapes it, as an oracle independent of it.</summary>
static class TaggregateFileTexts
{
   ///<summary>The text the store writes of <paramref name="snapshot"/>, of a vocab at <paramref name="version"/>.</summary>
   internal static string GetExpectedFileText(StoredVocabSnapshot snapshot, int version) =>
      $$"""
        {
          "$version": {{version}},
          "Id": "{{snapshot.Id.Value}}",
          "Question": {{JsonConvert.ToString(snapshot.Question)}},
          "Meaning": {{JsonConvert.ToString(snapshot.Meaning)}}
        }
        """;

   ///<summary>The text the store writes of <paramref name="snapshot"/>, of a sentence at <paramref name="version"/>.</summary>
   internal static string GetExpectedFileText(StoredSentenceSnapshot snapshot, int version) =>
      $$"""
        {
          "$version": {{version}},
          "Id": "{{snapshot.Id.Value}}",
          "Text": {{JsonConvert.ToString(snapshot.Text)}}
        }
        """;

   ///<summary>The text the store wrote of <paramref name="snapshot"/> before its files held the version.</summary>
   internal static string GetFileTextWithoutVersion(StoredVocabSnapshot snapshot)
   {
      var file = JsonNode.Parse(GetExpectedFileText(snapshot, version: 1))!.AsObject();
      file.Remove("$version");
      return file.ToJsonString(Indented);
   }

   static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, NewLine = "\n" };

   ///<summary>The same version and state as <see cref="GetExpectedFileText(Compze.Tests.Integration.CQRS.MemoryImageStateStore.StoredVocabSnapshot,int)"/>, written otherwise, as another<br/>
   /// program might: on one line.</summary>
   internal static string SerializeWithAlternateFormatting(StoredVocabSnapshot snapshot, int version) => JsonNode.Parse(GetExpectedFileText(snapshot, version))!.ToJsonString();

   ///<summary>The vocab's snapshot that <paramref name="text"/>, written by the store, holds.</summary>
   internal static StoredVocabSnapshot ReadVocab(string text)
   {
      var json = JsonNode.Parse(text)!;
      return new StoredVocabSnapshot(GetId(json), (string)json["Question"]!, (string)json["Meaning"]!);
   }

   ///<summary>The sentence's snapshot that <paramref name="text"/>, written by the store, holds.</summary>
   internal static StoredSentenceSnapshot ReadSentence(string text)
   {
      var json = JsonNode.Parse(text)!;
      return new StoredSentenceSnapshot(GetId(json), (string)json["Text"]!);
   }

   static EntityId GetId(JsonNode snapshot) => new(Guid.Parse((string)snapshot["Id"]!));
}
