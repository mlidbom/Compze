using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Benchmarks.Serialization;

namespace Compze.Tests.Benchmarks.MemoryImageStateStore;

///<summary>Indexes of the benchmarks' <see cref="Note"/>s like JAStudio's: 18 of them, as JAStudio declares, 3 for its kanji, 10 for its vocab<br/>
/// and 5 for its sentences. A note is a kanji, a vocab or a sentence by the last digit of its question, so that each note is filed in the<br/>
/// indexes of its kind alone, as each of JAStudio's notes is in those of its class, and every key function runs on every note.</summary>
///<remarks>Their keys are mixed as JAStudio's are: some of a single note, such as its question, some of a few, such as its question without its<br/>
/// last digit, and some of most notes of a kind, such as a kanji every note's question holds, as many sentences hold a common word.</remarks>
static class IndexesLikeJAStudios
{
   internal static MemoryImageStateStoreBuilder DeclaredIn(MemoryImageStateStoreBuilder store) => store
     .IndexOf<IKanjiQuestion>(Kind.Kanji, it => [it.Question])
     .IndexOf<IKanjiRadical>(Kind.Kanji, it => CharactersOf(it.Answer))
     .IndexOf<IKanjiReading>(Kind.Kanji, it => CharactersOf(it.Question))
     .IndexOf<IVocabQuestion>(Kind.Vocab, it => [it.Question])
     .IndexOf<IVocabReferenceNamingIt>(Kind.Vocab, it => [$"{it.Question}: {it.Answer}"])
     .IndexOf<IVocabForm>(Kind.Vocab, it => [it.Question, it.Question[..3]])
     .IndexOf<IVocabFormStart>(Kind.Vocab, it => StartsOf(it.Question))
     .IndexOf<IVocabCompoundPart>(Kind.Vocab, it => PairsOfCharactersOf(it.Question))
     .IndexOf<IVocabDerivedFrom>(Kind.Vocab, it => [it.Question[..3]])
     .IndexOf<IVocabKanjiInTheMainForm>(Kind.Vocab, it => KanjiOf(it.Question))
     .IndexOf<IVocabKanjiInAnyForm>(Kind.Vocab, it => KanjiOf(it.Question + it.Sentences[0].Text))
     .IndexOf<IVocabReading>(Kind.Vocab, it => [it.Question.Replace("食", "た", StringComparison.Ordinal)])
     .IndexOf<IVocabStem>(Kind.Vocab, it => [it.Question[..^1]])
     .IndexOf<ISentenceQuestion>(Kind.Sentence, it => [it.Sentences[0].Text])
     .IndexOf<ISentenceWord>(Kind.Sentence, it => it.Sentences.SelectMany(sentence => PairsOfCharactersOf(sentence.Text)))
     .IndexOf<ISentenceMatchedVocab>(Kind.Sentence, it => it.Sentences.SelectMany(sentence => sentence.Translation.Split(' ')))
     .IndexOf<ISentenceHighlightedWord>(Kind.Sentence, it => it.Flags.Where(flag => flag.Value).Select(flag => flag.Key))
     .IndexOf<ISentenceWordMarkedAsMatchedIncorrectly>(Kind.Sentence, it => it.Question.EndsWith("00", StringComparison.Ordinal) ? ["パン"] : []);

   enum Kind { Kanji, Vocab, Sentence }

   extension(MemoryImageStateStoreBuilder @this)
   {
      ///<summary>Declares the index that <typeparamref name="TIndex"/> names: it files each note of <paramref name="kind"/> under the keys<br/>
      /// <paramref name="keysOf"/> gives its content, and no other note.</summary>
      MemoryImageStateStoreBuilder IndexOf<TIndex>(Kind kind, Func<NoteContent, IEnumerable<string>> keysOf) =>
         @this.Index<Note, Key<TIndex>>(note => KindOf(note) == kind ? keysOf(note.Content).Distinct().Select(it => new Key<TIndex>(it)) : []);
   }

   static Kind KindOf(Note note) => (Kind)((note.Content.Question[^1] - '0') % 3);

   static IEnumerable<string> CharactersOf(string text) => text.Select(it => it.ToString());

   static IEnumerable<string> KanjiOf(string text) => text.Where(it => it is >= (char)0x4E00 and <= (char)0x9FFF).Select(it => it.ToString());

   static IEnumerable<string> PairsOfCharactersOf(string text) => Enumerable.Range(0, text.Length - 1).Select(start => text.Substring(start, 2));

   static IEnumerable<string> StartsOf(string text) => Enumerable.Range(1, text.Length).Select(length => text[..length]);

   ///<summary>A key of the index that <typeparamref name="TIndex"/> names: a text, as each of JAStudio's key types holds.</summary>
   internal readonly struct Key<TIndex> : IEquatable<Key<TIndex>>
   {
      readonly string _text;

      internal Key(string text) => _text = text;

      public bool Equals(Key<TIndex> other) => string.Equals(_text, other._text, StringComparison.Ordinal);
      public override bool Equals(object? obj) => obj is Key<TIndex> other && Equals(other);
      public override int GetHashCode() => _text.GetHashCode(StringComparison.Ordinal);
   }

   internal interface IKanjiQuestion;
   internal interface IKanjiRadical;
   internal interface IKanjiReading;
   internal interface IVocabQuestion;
   internal interface IVocabReferenceNamingIt;
   internal interface IVocabForm;
   internal interface IVocabFormStart;
   internal interface IVocabCompoundPart;
   internal interface IVocabDerivedFrom;
   internal interface IVocabKanjiInTheMainForm;
   internal interface IVocabKanjiInAnyForm;
   internal interface IVocabReading;
   internal interface IVocabStem;
   internal interface ISentenceQuestion;
   internal interface ISentenceWord;
   internal interface ISentenceMatchedVocab;
   internal interface ISentenceHighlightedWord;
   internal interface ISentenceWordMarkedAsMatchedIncorrectly;
}
