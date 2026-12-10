using Microsoft.CodeAnalysis;

namespace Compze.Tessaging.Abstractions.Analyzers._private;

/// <summary>
/// A rule of the structure of tevents, as the warning a consumer's build gives where code breaks it: its id, its title, and a message<br/>
/// that says why the code is wrong and what to do instead, with a link to the section of compze.net's page that explains the rule.
/// </summary>
static class TeventStructureRule
{
   //review-naming: CompzeTeventive0001 to CompzeTeventive0003 and CompzeTeventive0009 to CompzeTeventive0014, the ids of the warnings of
   //   every tevent's structure, kept from when Compze.Teventive's analyzers gave them for a taggregate's tevents alone.
   const string Category = "Design";

   //todo: the help pages of the rules made general for every tevent, once Magnus has decided on them (2026-12-10, topic
   //   2467635887c8412e9ebb273fec1f064a). Until then the links go to the page on the structure of a taggregate's tevents.
   const string ThePageOnTheStructure = "https://compze.net/Compze/Teventive/Taggregates/_docs/tevent-structure.html";

   internal static DiagnosticDescriptor Warning(string id, string title, string message) =>
      new(id,
          title,
          message,
          Category,
          DiagnosticSeverity.Warning,
          //wip: off by default until Magnus has decided whether they come on by default (2026-12-10, topic d593be2e349e429d812d579a654bbc6e).
          //   Compze's own build turns them on in the repository's .editorconfig.
          isEnabledByDefault: false,
          helpLinkUri: $"{ThePageOnTheStructure}#{id}");
}
