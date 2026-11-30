using Compze.Abstractions;

namespace Compze.Tests.Benchmarks.Serialization;

///<summary>The benchmarks' notes shaped as domain types often hold their state: each class created through its non-public default<br/>
/// constructor, and its values set through private setters and the fields behind get-only auto-properties, never through a constructor's<br/>
/// parameters as <see cref="Serialization.NoteSnapshot"/>'s are.</summary>
///<remarks>Newtonsoft sets such members through delegates it compiles. Compze's System.Text.Json serializer sets them its own way, in<br/>
/// <c>DomainTypesAsTheyAre</c>, which this shape measures.</remarks>
static class KeptInPrivateMembers
{
   internal static NoteSnapshot SnapshotOf(Serialization.NoteSnapshot snapshot) => new(snapshot.Id, ContentOf(snapshot.Content));

   static NoteContent ContentOf(Serialization.NoteContent content) =>
      new(content.Question,
          content.Answer,
          [..content.Sentences.Select(it => new Sentence(it.Text, it.Translation, it.Position))],
          content.Flags,
          [..content.Conditions.Select(ConditionOf)]);

   static IMatchCondition ConditionOf(IMatchCondition condition) => condition switch
   {
      Serialization.ContainsWord it => new ContainsWord(it.Word),
      Serialization.StartsWith it => new StartsWith(it.Prefix, it.IgnoringKana),
      _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, null)
   };

   internal class NoteSnapshot
   {
      NoteSnapshot() {}

      public NoteSnapshot(TaggregateId id, NoteContent content)
      {
         Id = id;
         Content = content;
      }

      public TaggregateId Id { get; private set; } = null!;
      public NoteContent Content { get; } = null!;
   }

   internal class NoteContent
   {
      NoteContent() {}

      public NoteContent(string question, string answer, IReadOnlyList<Sentence> sentences, IReadOnlyDictionary<string, bool> flags, IReadOnlyList<IMatchCondition> conditions)
      {
         Question = question;
         Answer = answer;
         Sentences = sentences;
         Flags = flags;
         Conditions = conditions;
      }

      public string Question { get; private set; } = null!;
      public string Answer { get; } = null!;
      public IReadOnlyList<Sentence> Sentences { get; } = null!;
      public IReadOnlyDictionary<string, bool> Flags { get; private set; } = null!;
      public IReadOnlyList<IMatchCondition> Conditions { get; } = null!;
   }

   internal class Sentence
   {
      Sentence() {}

      public Sentence(string text, string translation, int position)
      {
         Text = text;
         Translation = translation;
         Position = position;
      }

      public string Text { get; private set; } = null!;
      public string Translation { get; } = null!;
      public int Position { get; private set; }
   }

   internal class ContainsWord : IMatchCondition
   {
      ContainsWord() {}

      public ContainsWord(string word) => Word = word;

      public string Word { get; private set; } = null!;
   }

   internal class StartsWith : IMatchCondition
   {
      StartsWith() {}

      public StartsWith(string prefix, bool ignoringKana)
      {
         Prefix = prefix;
         IgnoringKana = ignoringKana;
      }

      public string Prefix { get; } = null!;
      public bool IgnoringKana { get; private set; }
   }
}
