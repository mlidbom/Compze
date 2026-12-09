using System.Reflection;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers.InternalSpecifications;

/// <summary>
/// Builds <see cref="TypeNameMapper"/> instances directly from stated mappings, bypassing <see cref="TypeMapBuilder"/>
/// and the framework stability it seeds. That lets a specification state exactly which mappings exist — including none
/// at all, which is what specifies the difference a declaration makes.
/// </summary>
static class TypeNameMapperFixture
{
   internal static TypeNameMapper MapperWith(Dictionary<Type, Guid>? leafMappings = null,
                                             Dictionary<Type, Guid>? openGenericMappings = null,
                                             IEnumerable<Assembly>? stableAssemblies = null,
                                             IEnumerable<string>? stablePublicKeyTokens = null) =>
      new(new TypeMapContent(leafTypeMappings: (leafMappings ?? []).Select(it => (it.Key, it.Value)),
                             retiredGuids: [],
                             openGenericTypeMappings: (openGenericMappings ?? []).Select(it => (it.Key, it.Value)),
                             assembliesDeclaredStableNamed: stableAssemblies ?? [],
                             stablePublicKeyTokens: stablePublicKeyTokens ?? []));
}
