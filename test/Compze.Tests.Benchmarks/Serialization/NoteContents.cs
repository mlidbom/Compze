namespace Compze.Tests.Benchmarks.Serialization;

///<summary>The content of the benchmarks' notes, shaped like JAStudio's: a question, an answer, five sentences, three flags, and as many<br/>
/// conditions, values declared as an interface, as the benchmark requests.</summary>
static class NoteContents
{
   internal static NoteContent CreateJAStudioStyleContent(int noteIndex, int conditions) =>
      new(question: $"食べる{noteIndex}",
          answer: "to eat",
          sentences: [..Enumerable.Range(0, 5).Select(position => new Sentence($"毎朝パンを食べる。{noteIndex}-{position}", "I eat bread every morning.", position))],
          flags: new Dictionary<string, bool> { ["suspended"] = false, ["verified"] = true, ["has-audio"] = noteIndex % 2 == 0 },
          conditions: [..Enumerable.Range(0, conditions).Select(IMatchCondition (it) => it % 2 == 0 ? new ContainsWord($"食べ{it}") : new StartsWith("毎", ignoringKana: true))]);
}
