using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._private;

/// <summary>An array type wrapping an element type identifier: <c>Element[], AssemblyName</c> or <c>Element[,], AssemblyName</c>.</summary>
sealed class ArrayTypeIdentifier(TypeIdentifier element, int rank) : TypeIdentifier
{
   public TypeIdentifier Element { get; } = element;
   public int Rank { get; } = rank;

   string ArraySuffix => Rank == 1 ? "[]" : $"[{new string(',', Rank - 1)}]";

   internal override string TypePart => $"{Element.TypePart}{ArraySuffix}";
   internal override string AssemblyPart => Element.AssemblyPart;

   internal override IEnumerable<Guid> MappedLeafGuids => Element.MappedLeafGuids;

   internal override bool TryResolveToType(ITypeMappingLookup lookup, [NotNullWhen(true)] out Type? type)
   {
      type = Element.TryResolveToType(lookup, out var elementType)
                ? Rank == 1 ? elementType.MakeArrayType() : elementType.MakeArrayType(Rank)
                : null;
      return type != null;
   }

   internal override TypeIdentifier TransformToPersisted(ITypeMappingLookup lookup) =>
      new ArrayTypeIdentifier(Element.TransformToPersisted(lookup), Rank);
}
