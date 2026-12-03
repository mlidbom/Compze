using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._private;

/// <summary>
/// A leaf type with an explicitly assigned GUID: <c>Guid, 0</c>. Internal parse-tree node;
/// the canonical leaf-mapped string it produces (<c>"GUID, 0"</c>) is what storage layers persist.
/// </summary>
sealed class MappedTypeIdentifier(Guid guidValue) : TypeIdentifier
{
   public Guid GuidValue { get; } = guidValue;

   internal override string TypePart => GuidValue.ToString();
   internal override string AssemblyPart => "0";

   internal override IEnumerable<Guid> MappedLeafGuids => [GuidValue];

   internal override bool TryResolveToType(ITypeMappingLookup lookup, [NotNullWhen(true)] out Type? type) => lookup.TryGetLeafType(GuidValue, out type);
   internal override TypeIdentifier TransformToPersisted(ITypeMappingLookup lookup) => this;

   // Override equality to use GUID directly — faster than string comparison
   public override bool Equals(object? obj) => obj is MappedTypeIdentifier other && GuidValue == other.GuidValue;
   public override int GetHashCode() => GuidValue.GetHashCode();
}
