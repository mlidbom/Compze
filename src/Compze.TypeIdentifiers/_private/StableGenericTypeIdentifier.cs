using System.Diagnostics.CodeAnalysis;
using Compze.TypeIdentifiers._private;

namespace Compze.TypeIdentifiers._private;

/// <summary>A stable generic type: <c>TypeName[[ arg1 ],[ arg2 ]], AssemblyName</c>.</summary>
sealed class StableGenericTypeIdentifier(string typeName, string assemblyName, TypeIdentifier[] typeArguments) : TypeIdentifier
{
   public string TypeName { get; } = typeName;
   public string AssemblyName { get; } = assemblyName;
   public TypeIdentifier[] TypeArguments { get; } = typeArguments;

   internal override string TypePart
   {
      get
      {
         var argsString = string.Join(",", TypeArguments.Select(arg => $"[{arg.StringRepresentation}]"));
         return $"{TypeName}[{argsString}]";
      }
   }

   internal override string AssemblyPart => AssemblyName;

   internal override bool TryResolveToType(ITypeMappingLookup lookup, [NotNullWhen(true)] out Type? type)
   {
      var openGenericType = Type.GetType($"{TypeName}, {AssemblyName}");
      type = openGenericType != null && TryResolveEach(TypeArguments, lookup, out var typeArguments)
                ? openGenericType.MakeGenericType(typeArguments)
                : null;
      return type != null;
   }

   internal override TypeIdentifier TransformToPersisted(ITypeMappingLookup lookup)
   {
      var transformedArgs = TypeArguments.Select(arg => arg.TransformToPersisted(lookup)).ToArray();

      var openGenericAqn = $"{TypeName}, {AssemblyName}";
      var openGenericType = Type.GetType(openGenericAqn);
      if(openGenericType != null)
      {
         if(lookup.TryGetOpenGenericGuid(openGenericType, out var guid))
            return new MappedGenericTypeIdentifier(guid, transformedArgs);

         if(lookup.IsStableType(openGenericType))
            return new StableGenericTypeIdentifier(TypeName, AssemblyName, transformedArgs);
      }

      throw new InvalidOperationException(
         $"Open generic type '{TypeName}' from assembly '{AssemblyName}' is not mapped and its assembly is not registered as stable.");
   }
}
