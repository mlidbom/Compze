namespace Compze.Tessaging.TessageBus._private.GoneTypes;

partial class PendingTessages
{
   ///<summary>Those of an endpoint's pending tessages of one kind, such as those to send, whose types are gone from its code.</summary>
   ///<param name="kind">The kind, as a heading.</param>
   ///<param name="descriptions">A line for each type, or for each type and receiver: its name, and how many tessages there are.</param>
   ///<param name="deletionStatements">The SQL that deletes them.</param>
   internal sealed class OfGoneTypes(string kind, IEnumerable<string> descriptions, IReadOnlyList<string> deletionStatements)
   {
      readonly string _kind = kind;
      readonly IReadOnlyList<string> _descriptions = [..descriptions.Order(StringComparer.Ordinal)];

      internal bool IsEmpty => _descriptions.Count == 0;

      ///<summary>The kind, and below it a list of the types.</summary>
      internal string Description => string.Join(Environment.NewLine, _descriptions.Select(it => $"- {it}").Prepend($"{_kind}:"));

      internal IReadOnlyList<string> DeletionStatements { get; } = deletionStatements;
   }
}
