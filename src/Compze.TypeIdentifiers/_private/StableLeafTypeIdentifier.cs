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

   internal override TypeIdentifier TransformToPersisted(ITypeMappingLookup lookup)
   {
      var leafType = StableTypeName.Resolve(TypeName, AssemblyName);
      if(leafType != null)
      {
         if(lookup.TryGetLeafTypeGuid(leafType, out var guid))
            return new MappedTypeIdentifier(guid);

         if(lookup.IsStableType(leafType))
            return this;
      }

      throw new InvalidOperationException(
         $"Type '{TypeName}' from assembly '{AssemblyName}' is not mapped and its assembly is not registered as stable.");
   }
}
