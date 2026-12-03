using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._private;

/// <summary>A mapped generic type identified by GUID: <c>Guid[[ arg1 ],[ arg2 ]], 0</c>.</summary>
sealed class MappedGenericTypeIdentifier(Guid guidValue, TypeIdentifier[] typeArguments) : TypeIdentifier
{
   public Guid GuidValue { get; } = guidValue;
   public TypeIdentifier[] TypeArguments { get; } = typeArguments;

   internal override string TypePart
   {
      get
      {
         var argsString = string.Join(",", TypeArguments.Select(arg => $"[{arg.StringRepresentation}]"));
         return $"{GuidValue}[{argsString}]";
      }
   }

   internal override string AssemblyPart => "0";

   internal override IEnumerable<Guid> MappedLeafGuids => TypeArguments.SelectMany(it => it.MappedLeafGuids);

   internal override bool TryResolveToType(ITypeMappingLookup lookup, [NotNullWhen(true)] out Type? type)
   {
      type = lookup.TryGetOpenGenericType(GuidValue, out var openGenericType) && TryResolveEach(TypeArguments, lookup, out var typeArguments)
                ? openGenericType.MakeGenericType(typeArguments)
                : null;
      return type != null;
   }

   internal override TypeIdentifier TransformToPersisted(ITypeMappingLookup lookup) => this;
}
