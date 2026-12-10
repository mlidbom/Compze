using Microsoft.CodeAnalysis;

namespace Compze.TypeIdentifiers.Analyzers._private;

/// <summary>
/// Which types of a compilation can be a value, and so need a type id where the assembly's type mapper maps every type that can be:<br/>
/// classes, structs, interfaces and enums, abstract and generic ones included, as Compze writes the type id of an array's or a<br/>
/// generic type's items too, such as an array of an interface held as an <c>IReadOnlyList&lt;T&gt;</c>.
/// </summary>
/// <remarks>
/// What can never be a value needs none: a static class, a delegate, a ref struct, which can't be held behind another type, an<br/>
/// attribute, a JSON converter, the type mapper itself, and what the compiler makes, such as the class of top-level statements<br/>
/// and a type of one file only, whose name in the assembly the compiler makes from the file's. A type declared only in generated<br/>
/// code isn't given to the analyzer at all: a source generator makes it at each build.
/// </remarks>
sealed class TypesThatCanBeAValue
{
   readonly INamedTypeSymbol _assemblyTypeMapper;
   readonly INamedTypeSymbol? _attribute;
   readonly INamedTypeSymbol? _jsonConverter;

   internal TypesThatCanBeAValue(Compilation compilation, INamedTypeSymbol assemblyTypeMapper)
   {
      _assemblyTypeMapper = assemblyTypeMapper;
      _attribute = compilation.GetTypeByMetadataName("System.Attribute");
      _jsonConverter = compilation.GetTypeByMetadataName("System.Text.Json.Serialization.JsonConverter");
   }

   internal bool Include(INamedTypeSymbol type) =>
      type.TypeKind is TypeKind.Class or TypeKind.Struct or TypeKind.Interface or TypeKind.Enum
      && !type.IsStatic
      && !type.IsRefLikeType
      && !type.IsImplicitlyDeclared
      && !type.IsFileLocal
      && !DerivesFrom(type, _attribute)
      && !DerivesFrom(type, _jsonConverter)
      && !type.AllInterfaces.Contains(_assemblyTypeMapper, SymbolEqualityComparer.Default);

   static bool DerivesFrom(INamedTypeSymbol type, INamedTypeSymbol? baseClass)
   {
      if(baseClass is null) return false;
      for(var classOfIt = type.BaseType; classOfIt is not null; classOfIt = classOfIt.BaseType)
      {
         if(SymbolEqualityComparer.Default.Equals(classOfIt.OriginalDefinition, baseClass)) return true;
      }
      return false;
   }
}
