using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>
/// A rule of the structure of a taggregate's tevents, as the warning a consumer's build gives where code breaks it: its id, its<br/>
/// title, and a message that says why the code is wrong and what to do instead, with a link to the section of compze.net's page<br/>
/// on the structure that explains the rule.
/// </summary>
static class TeventStructureRule
{
   const string Category = "Design";
   const string TeventStructurePageUrl = "https://compze.net/Compze/Teventive/Taggregates/_docs/tevent-structure.html";

   internal static DiagnosticDescriptor Warning(string id, string title, string message) =>
      new(id,
          title,
          message,
          Category,
          DiagnosticSeverity.Warning,
          isEnabledByDefault: true,
          helpLinkUri: $"{TeventStructurePageUrl}#{id}");
}
