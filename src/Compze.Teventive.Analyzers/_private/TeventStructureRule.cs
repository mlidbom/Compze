using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>
/// A rule of the structure of a taggregate's tevents, as the warning a consumer's build gives where code breaks it: its id, its<br/>
/// title, and a message that says why the code is wrong and what to do instead, with a link to the section of compze.net's page<br/>
/// on the structure that explains the rule.
/// </summary>
static class TeventStructureRule
{
   //review-naming: CompzeTeventive0001 to CompzeTeventive0012, the ids of the warnings, which a consumer sees in the build's log, in the IDE,
   //   and in a #pragma or an .editorconfig line that turns one off. Chosen without asking, after CompzeThreading1001's pattern. A rule
   //   that survived Magnus's review retained its id. A new rule received a new id; 0006 and 0008, replaced and dropped, are retired.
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
