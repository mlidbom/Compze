using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._private;

/// <summary>A stable non-generic type: <c>TypeName, AssemblyName</c>.</summary>
sealed class StableLeafTypeIdentifier(string typeName, string assemblyName) : TypeIdentifier
{
   public string TypeName { get; } = typeName;
   public string AssemblyName { get; } = assemblyName;

   internal override string TypePart => TypeName;
   internal override string AssemblyPart => AssemblyName;

   internal override bool TryResolveToType(ITypeMappingLookup lookup, [NotNullWhen(true)] out Type? type)
   {
      type = StableTypeName.Resolve(TypeName, AssemblyName);
      return type != null;
   }
}
