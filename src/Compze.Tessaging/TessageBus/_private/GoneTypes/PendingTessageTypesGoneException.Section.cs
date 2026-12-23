namespace Compze.Tessaging.TessageBus._private.GoneTypes;

partial class PendingTessageTypesGoneException
{
   ///<summary>What the message says of one kind of pending tessages, such as those to send, whose types are gone.</summary>
   ///<param name="heading">The kind of tessages.</param>
   ///<param name="lines">One for each type, or for each type and receiver: its name, and how many tessages there are.</param>
   ///<param name="deletionStatements">The SQL that deletes them.</param>
   internal sealed class Section(string heading, IEnumerable<string> lines, IReadOnlyList<string> deletionStatements)
   {
      readonly string _heading = heading;
      readonly IReadOnlyList<string> _lines = [..lines.Order(StringComparer.Ordinal)];

      internal bool IsEmpty => _lines.Count == 0;
      internal string Text => string.Join(Environment.NewLine, _lines.Select(it => $"- {it}").Prepend($"{_heading}:"));
      internal IReadOnlyList<string> DeletionStatements { get; } = deletionStatements;
   }
}
