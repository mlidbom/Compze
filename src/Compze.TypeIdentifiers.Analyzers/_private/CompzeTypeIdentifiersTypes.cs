using Microsoft.CodeAnalysis;

namespace Compze.TypeIdentifiers.Analyzers._private;

/// <summary>
/// The types of Compze.TypeIdentifiers that an assembly's type mapper is declared and written with, as one compilation sees them:<br/>
/// <c>AssemblyTypeMapperAttribute</c>, which names the mapper, <c>IAssemblyTypeMapper</c>, which it implements, and<br/>
/// <c>IAssemblyTypeMappingRegistrar</c>, whose methods it maps types with.
/// </summary>
sealed class CompzeTypeIdentifiersTypes
{
   internal INamedTypeSymbol AssemblyTypeMapperAttribute { get; }
   internal INamedTypeSymbol AssemblyTypeMapper { get; }
   internal INamedTypeSymbol AssemblyTypeMappingRegistrar { get; }

   CompzeTypeIdentifiersTypes(INamedTypeSymbol assemblyTypeMapperAttribute, INamedTypeSymbol assemblyTypeMapper, INamedTypeSymbol assemblyTypeMappingRegistrar)
   {
      AssemblyTypeMapperAttribute = assemblyTypeMapperAttribute;
      AssemblyTypeMapper = assemblyTypeMapper;
      AssemblyTypeMappingRegistrar = assemblyTypeMappingRegistrar;
   }

   /// <summary>Compze.TypeIdentifiers' types as <paramref name="compilation"/> sees them, or null when it doesn't reference Compze.TypeIdentifiers.</summary>
   internal static CompzeTypeIdentifiersTypes? Of(Compilation compilation) =>
      compilation.GetTypeByMetadataName("Compze.TypeIdentifiers.AssemblyTypeMapperAttribute") is {} assemblyTypeMapperAttribute
      && compilation.GetTypeByMetadataName("Compze.TypeIdentifiers.IAssemblyTypeMapper") is {} assemblyTypeMapper
      && compilation.GetTypeByMetadataName("Compze.TypeIdentifiers.IAssemblyTypeMappingRegistrar") is {} assemblyTypeMappingRegistrar
         ? new CompzeTypeIdentifiersTypes(assemblyTypeMapperAttribute, assemblyTypeMapper, assemblyTypeMappingRegistrar)
         : null;

   /// <summary>Whether <paramref name="method"/> is one of <c>IAssemblyTypeMappingRegistrar</c>'s, such as <c>Map&lt;T&gt;</c>.</summary>
   internal bool IsAMethodOfTheRegistrar(IMethodSymbol method) =>
      SymbolEqualityComparer.Default.Equals(method.ContainingType.OriginalDefinition, AssemblyTypeMappingRegistrar);
}
