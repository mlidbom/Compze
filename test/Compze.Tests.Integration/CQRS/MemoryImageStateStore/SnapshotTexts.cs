using System.Text.Json.Nodes;
using Compze.Abstractions;
using Compze.Hosting.Testing;
using Compze.Internals.Testing;
using Newtonsoft.Json;

namespace Compze.Tests.Integration.CQRS.MemoryImageStateStore;

///<summary>The texts a memory image state store's files and rows hold of the specifications' snapshots: exactly what the current test's<br/>
/// serializer of snapshots writes, and what another program might write of the same state, and the snapshots a text holds. Written out<br/>
/// here, so that a specification pins the format the store keeps, for each serializer: Newtonsoft writes an id as an object holding its<br/>
/// value, System.Text.Json as its value.</summary>
static class SnapshotTexts
{
   ///<summary>The text Compze's serializer writes of <paramref name="snapshot"/>.</summary>
   internal static string AsCompzesSerializerWritesIt(StoredVocabSnapshot snapshot) =>
      $$"""
        {
          "Id": {{TheIdAsWritten(snapshot.Id)}},
          "Question": {{JsonConvert.ToString(snapshot.Question)}},
          "Meaning": {{JsonConvert.ToString(snapshot.Meaning)}}
        }
        """.ReplaceLineEndings();

   ///<summary>The text Compze's serializer writes of <paramref name="snapshot"/>.</summary>
   internal static string AsCompzesSerializerWritesIt(StoredSentenceSnapshot snapshot) =>
      $$"""
        {
          "Id": {{TheIdAsWritten(snapshot.Id)}},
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

   ///<summary>The text the current test's serializer writes of <paramref name="id"/>, as the value of a member.</summary>
   static string TheIdAsWritten(TaggregateId id) => TestEnv.Serializer switch
   {
      Serializer.Newtonsoft => $$"""
                                 {
                                     "Value": "{{id.Value}}"
                                   }
                                 """,
      Serializer.SystemTextJson => $"\"{id.Value}\"",
      _ => throw new ArgumentOutOfRangeException(nameof(id), TestEnv.Serializer, "No snapshot text for this serializer.")
   };

   static TaggregateId TheIdIn(JsonNode snapshot) => new(Guid.Parse((string)(snapshot["Id"] is JsonObject idObject ? idObject["Value"] : snapshot["Id"])!));
}
