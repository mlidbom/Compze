using Microsoft.CodeAnalysis;

namespace Compze.Teventive.Analyzers._private;

/// <summary>Recognizes the properties whose values Compze's serializer restores from a stored or sent object.</summary>
static class DeserializableProperties
{
   internal static bool Includes(IPropertySymbol property, INamedTypeSymbol type) =>
      property is { IsStatic: false, IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public }
      && !property.GetAttributes().Any(IsIgnored)
      && CanRestoreValue(property, type);

   internal static bool CanRestoreValue(IPropertySymbol property, INamedTypeSymbol type) =>
      !IsComputed(property) || HasDeserializationConstructorParameter(property, type);

   static bool IsIgnored(AttributeData attribute) =>
      attribute.AttributeClass?.ToDisplayString() switch
      {
         "System.Runtime.Serialization.IgnoreDataMemberAttribute" => true,
         "System.Text.Json.Serialization.JsonIgnoreAttribute" => !attribute.NamedArguments.Any(it => it.Key == "Condition" && it.Value.Value is 0 or 2 or 3),
         _ => false
      };

   /// <summary>Whether <paramref name="property"/> has no setter, init accessors included, and no compiler-generated backing field.</summary>
   static bool IsComputed(IPropertySymbol property) =>
      property.SetMethod is null
      && !property.ContainingType.GetMembers().OfType<IFieldSymbol>().Any(it => SymbolEqualityComparer.Default.Equals(it.AssociatedSymbol, property));

   /// <summary>
   /// Whether the constructor Compze's serializer creates a <paramref name="type"/> with takes a parameter named as <paramref name="property"/>,<br/>
   /// ignoring case, which the serializer passes the property's value.
   /// </summary>
   static bool HasDeserializationConstructorParameter(IPropertySymbol property, INamedTypeSymbol type) =>
      FindDeserializationConstructor(type) is {} constructor && constructor.Parameters.Any(it => string.Equals(it.Name, property.Name, StringComparison.OrdinalIgnoreCase));

   /// <summary>
   /// The constructor Compze's serializer creates a <paramref name="type"/> with: the one marked with System.Text.Json's <c>JsonConstructor</c>;<br/>
   /// else one that takes nothing, public or not; else the one public constructor, if there is only one.
   /// </summary>
   static IMethodSymbol? FindDeserializationConstructor(INamedTypeSymbol type)
   {
      var constructors = type.InstanceConstructors.Where(it => !it.Parameters.Any(parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, type))).ToList();
      var publicConstructors = constructors.Where(it => it.DeclaredAccessibility == Accessibility.Public).ToList();
      return constructors.FirstOrDefault(it => it.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonConstructorAttribute"))
          ?? constructors.FirstOrDefault(it => it.Parameters.Length == 0)
          ?? (publicConstructors.Count == 1 ? publicConstructors[0] : null);
   }
}
