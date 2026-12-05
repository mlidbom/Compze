using System.Text.Json.Nodes;
using Compze.Abstractions;
using Newtonsoft.Json;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The texts a memory image state store's files and rows hold of the specifications' snapshots: exactly what Compze's serializer<br/>
/// of snapshots writes, and what another program might write of the same state, and the snapshots a text holds. Written<br/>
/// out here, so that a specification pins the format the store keeps. Newtonsoft's <c>JsonConvert.ToString</c> writes each text as<br/>
/// Compze's serializer escapes it, as an oracle independent of it.</summary>
static class SnapshotTexts
{
   ///<summary>The text Compze's serializer writes of <paramref name="snapshot"/>.</summary>
   internal static string AsCompzesSerializerWritesIt(StoredVocabSnapshot snapshot) =>
      $$"""
        {
          "Id": "{{snapshot.Id.Value}}",
          "Question": {{JsonConvert.ToString(snapshot.Question)}},
          "Meaning": {{JsonConvert.ToString(snapshot.Meaning)}}
        }
        """.ReplaceLineEndings();

   ///<summary>The text Compze's serializer writes of <paramref name="snapshot"/>.</summary>
   internal static string AsCompzesSerializerWritesIt(StoredSentenceSnapshot snapshot) =>
      $$"""
        {
          "Id": "{{snapshot.Id.Value}}",
          "Text": {{JsonConvert.ToString(snapshot.Text)}}
        }
        """.ReplaceLineEndings();

   ///<summary>The same state as <see cref="AsCompzesSerializerWritesIt(StoredVocabSnapshot)"/>, written otherwise, as another program might: on<br/>
   /// one line.</summary>
   internal static string AsAnotherProgramWritesIt(StoredVocabSnapshot snapshot) => JsonNode.Parse(AsCompzesSerializerWritesIt(snapshot))!.ToJsonString();

   ///<summary>The vocab's snapshot that <paramref name="text"/>, written by the store, holds.</summary>
   internal static StoredVocabSnapshot VocabIn(string text)
   {
      var json = JsonNode.Parse(text)!;
      return new StoredVocabSnapshot(TheIdIn(json), (string)json["Question"]!, (string)json["Meaning"]!);
   }

   ///<summary>The sentence's snapshot that <paramref name="text"/>, written by the store, holds.</summary>
   internal static StoredSentenceSnapshot SentenceIn(string text)
   {
      var json = JsonNode.Parse(text)!;
      return new StoredSentenceSnapshot(TheIdIn(json), (string)json["Text"]!);
   }

   static EntityId TheIdIn(JsonNode snapshot) => new(Guid.Parse((string)snapshot["Id"]!));
}
