using Compze.Teventive.MemoryImageStateStore;
using Compze.Tests.Benchmarks.Serialization;

namespace Compze.Tests.Benchmarks.MemoryImageStateStore;

///<summary>Indexes of the benchmarks' <see cref="Note"/>s like JAStudio's: 18 of them, as JAStudio declares, 3 for its kanji, 10 for its vocab<br/>
/// and 5 for its sentences. A note is a kanji, a vocab or a sentence by the last digit of its question, so that each note is filed in the<br/>
/// indexes of its kind alone, as each of JAStudio's notes is in those of its class, and every key function runs on every note.</summary>
///<remarks>Their keys are mixed as JAStudio's are: some of a single note, such as its question, some of a few, such as its question without its<br/>
/// last digit, and some of most notes of a kind, such as a kanji every note's question holds, as many sentences hold a common word.</remarks>
static class JAStudioStyleIndexes
{
   internal static MemoryImageStateStoreBuilder DeclareIndexes(MemoryImageStateStoreBuilder store) => store
     .AddIndex<IKanjiQuestion>(Kind.Kanji, it => [it.Question])
     .AddIndex<IKanjiRadical>(Kind.Kanji, it => GetCharacters(it.Answer))
     .AddIndex<IKanjiReading>(Kind.Kanji, it => GetCharacters(it.Question))
     .AddIndex<IVocabQuestion>(Kind.Vocab, it => [it.Question])
     .AddIndex<IVocabReferenceText>(Kind.Vocab, it => [$"{it.Question}: {it.Answer}"])
     .AddIndex<IVocabForm>(Kind.Vocab, it => [it.Question, it.Question[..3]])
     .AddIndex<IVocabFormStart>(Kind.Vocab, it => GetPrefixes(it.Question))
     .AddIndex<IVocabCompoundPart>(Kind.Vocab, it => GetCharacterPairs(it.Question))
     .AddIndex<IVocabDerivationSource>(Kind.Vocab, it => [it.Question[..3]])
     .AddIndex<IVocabMainFormKanji>(Kind.Vocab, it => GetKanji(it.Question))
     .AddIndex<IVocabAllFormsKanji>(Kind.Vocab, it => GetKanji(it.Question + it.Sentences[0].Text))
     .AddIndex<IVocabReading>(Kind.Vocab, it => [it.Question.Replace("食", "た", StringComparison.Ordinal)])
     .AddIndex<IVocabStem>(Kind.Vocab, it => [it.Question[..^1]])
     .AddIndex<ISentenceQuestion>(Kind.Sentence, it => [it.Sentences[0].Text])
     .AddIndex<ISentenceWord>(Kind.Sentence, it => it.Sentences.SelectMany(sentence => GetCharacterPairs(sentence.Text)))
     .AddIndex<ISentenceMatchedVocab>(Kind.Sentence, it => it.Sentences.SelectMany(sentence => sentence.Translation.Split(' ')))
     .AddIndex<ISentenceHighlightedWord>(Kind.Sentence, it => it.Flags.Where(flag => flag.Value).Select(flag => flag.Key))
     .AddIndex<IIncorrectlyMatchedSentenceWord>(Kind.Sentence, it => it.Question.EndsWith("00", StringComparison.Ordinal) ? ["パン"] : []);

   enum Kind { Kanji, Vocab, Sentence }

   extension(MemoryImageStateStoreBuilder @this)
   {
      ///<summary>Declares the index that <typeparamref name="TIndex"/> names: it files each note of <paramref name="kind"/> under the keys<br/>
      /// <paramref name="getKeys"/> gives its content, and no other note.</summary>
      MemoryImageStateStoreBuilder AddIndex<TIndex>(Kind kind, Func<NoteContent, IEnumerable<string>> getKeys) =>
         @this.Index<Note, Key<TIndex>>(note => GetKind(note) == kind ? getKeys(note.Content).Distinct().Select(it => new Key<TIndex>(it)) : []);
   }

   static Kind GetKind(Note note) => (Kind)((note.Content.Question[^1] - '0') % 3);

   static IEnumerable<string> GetCharacters(string text) => text.Select(it => it.ToString());

   static IEnumerable<string> GetKanji(string text) => text.Where(it => it is >= (char)0x4E00 and <= (char)0x9FFF).Select(it => it.ToString());

   static IEnumerable<string> GetCharacterPairs(string text) => Enumerable.Range(0, text.Length - 1).Select(start => text.Substring(start, 2));

   static IEnumerable<string> GetPrefixes(string text) => Enumerable.Range(1, text.Length).Select(length => text[..length]);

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
   internal interface IVocabReferenceText;
   internal interface IVocabForm;
   internal interface IVocabFormStart;
   internal interface IVocabCompoundPart;
   internal interface IVocabDerivationSource;
   internal interface IVocabMainFormKanji;
   internal interface IVocabAllFormsKanji;
   internal interface IVocabReading;
   internal interface IVocabStem;
   internal interface ISentenceQuestion;
   internal interface ISentenceWord;
   internal interface ISentenceMatchedVocab;
   internal interface ISentenceHighlightedWord;
   internal interface IIncorrectlyMatchedSentenceWord;
}
