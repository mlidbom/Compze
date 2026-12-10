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
   //   that survived Magnus's review kept its id; a new rule took a new one; 0006 and 0008, replaced and dropped, are retired.
   const string Category = "Design";
   const string ThePageOnTheStructure = "https://compze.net/Compze/Teventive/Taggregates/_docs/tevent-structure.html";

   internal static DiagnosticDescriptor Warning(string id, string title, string message) =>
      new(id,
          title,
          message,
          Category,
          DiagnosticSeverity.Warning,
          //wip: off by default until Magnus has signed off on the rules, which are Teventive's fundamental design rules (Magnus,
          //   2026-12-10, topic d593be2e349e429d812d579a654bbc6e). Compze's own build turns them on in the repository's .editorconfig.
          isEnabledByDefault: false,
          helpLinkUri: $"{ThePageOnTheStructure}#{id}");
}
