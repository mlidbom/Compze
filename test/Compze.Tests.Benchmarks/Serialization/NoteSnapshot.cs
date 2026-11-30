using Compze.Abstractions;

namespace Compze.Tests.Benchmarks.Serialization;

class NoteSnapshot(TaggregateId id, NoteContent content)
{
   public TaggregateId Id { get; } = id;
   public NoteContent Content { get; } = content;
}

class NoteContent(string question, string answer, IReadOnlyList<Sentence> sentences, IReadOnlyDictionary<string, bool> flags, IReadOnlyList<IMatchCondition> conditions)
{
   public string Question { get; } = question;
   public string Answer { get; } = answer;
   public IReadOnlyList<Sentence> Sentences { get; } = sentences;
   public IReadOnlyDictionary<string, bool> Flags { get; } = flags;
   public IReadOnlyList<IMatchCondition> Conditions { get; } = conditions;
}

class Sentence(string text, string translation, int position)
{
   public string Text { get; } = text;
   public string Translation { get; } = translation;
   public int Position { get; } = position;
}

///<summary>A condition a sentence's match must meet: values declared as this interface are written with the <c>$type</c> of their own type.</summary>
interface IMatchCondition;

class ContainsWord(string word) : IMatchCondition
{
   public string Word { get; } = word;
}

class StartsWith(string prefix, bool ignoringKana) : IMatchCondition
{
   public string Prefix { get; } = prefix;
   public bool IgnoringKana { get; } = ignoringKana;
}
