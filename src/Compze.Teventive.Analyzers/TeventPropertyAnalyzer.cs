using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a property of a taggregate's tevent class, implementing a property of its tevent interfaces, that Compze's serializer<br/>
/// can't read back: one implemented explicitly, which it never writes, and one computed, with no setter and no field the compiler<br/>
/// keeps its value in, which it writes and never reads, unless the constructor it creates the class with takes a parameter of its name.
/// </summary>
/// <remarks>
/// A stored tevent, and one sent to another endpoint, is read back by Compze's serializer: through a non-public constructor, and into<br/>
/// properties with any setter, get-only auto-properties included. A property it can't read is left at its default in every tevent<br/>
/// read back, with no error.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventPropertyAnalyzer : DiagnosticAnalyzer
{
   //review-naming: CompzeTeventive0016, new: the id of the warning, after the other warnings of the structure of a taggregate's tevents.
   const string ItIsNotReadBack = "A tevent class's property is not read back when a stored or sent tevent is read";

   static readonly DiagnosticDescriptor IsImplementedExplicitlySoNotWritten = TeventStructureRule.Warning(
      "CompzeTeventive0016",
      ItIsNotReadBack,
      "'{0}' implements '{1}' explicitly, so Compze's serializer never writes it, and every '{2}' read back from a tevent store or another endpoint has '{1}' at its default. Implement it as a public property: a get-only auto-property set by the constructor, such as 'public {3} {4} {{ get; }} = {5};'.");

   static readonly DiagnosticDescriptor IsComputedSoNotReadBack = TeventStructureRule.Warning(
      "CompzeTeventive0016",
      ItIsNotReadBack,
      "'{0}' is computed: it has no setter, and no field the compiler keeps its value in, and the constructor Compze's serializer creates a '{2}' with takes no parameter named '{4}'. So the serializer writes it and never reads it back, and in every '{2}' read back from a tevent store or another endpoint, what it computes from was never read. Make it a get-only auto-property set by the constructor, such as 'public {3} {4} {{ get; }} = {5};'.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [IsImplementedExplicitlySoNotWritten, IsComputedSoNotReadBack];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.Of(compilation.Compilation) is not {} tevents) return;
         compilation.RegisterSymbolAction(type => Check(type, tevents), SymbolKind.NamedType);
      });
   }

   static void Check(SymbolAnalysisContext context, TaggregateTevents tevents)
   {
      var type = (INamedTypeSymbol)context.Symbol;
      if(!tevents.IsATeventClass(type)) return;

      foreach(var (implementation, implemented) in ThePropertiesItImplementsOfItsTeventInterfaces(type, tevents))
      {
         var rule = implementation.ExplicitInterfaceImplementations.Length > 0 ? IsImplementedExplicitlySoNotWritten
                  : IsComputed(implementation) && !IsSetThroughTheConstructorTheSerializerCalls(implementation, type) ? IsComputedSoNotReadBack
                  : null;
         if(rule is null) continue;
         context.ReportDiagnostic(Diagnostic.Create(rule,
                                                    implementation.Locations[0],
                                                    Display.Of(implementation),
                                                    Display.Of(implemented),
                                                    Display.Of(type),
                                                    Display.Of(implemented.Type),
                                                    implemented.Name,
                                                    TheParameterNameFor(implemented)));
      }
   }

   /// <summary>
   /// Each property <paramref name="type"/> declares that implements a property of a taggregate's tevent interface it implements, once,<br/>
   /// with the interface's property it implements: those of Compze's own interfaces are Compze's to keep.
   /// </summary>
   static IEnumerable<(IPropertySymbol Implementation, IPropertySymbol Implemented)> ThePropertiesItImplementsOfItsTeventInterfaces(INamedTypeSymbol type, TaggregateTevents tevents) =>
      type.AllInterfaces
          .Where(tevents.IsATeventInterface)
          .SelectMany(it => it.GetMembers().OfType<IPropertySymbol>())
          .Select(implemented => (Implementation: type.FindImplementationForInterfaceMember(implemented) as IPropertySymbol, Implemented: implemented))
          .Where(it => it.Implementation is not null && SymbolEqualityComparer.Default.Equals(it.Implementation.ContainingType, type))
          .GroupBy(it => it.Implementation!, SymbolEqualityComparer.Default)
          .Select(it => (Implementation: it.First().Implementation!, it.First().Implemented));

   /// <summary>Whether <paramref name="property"/> has no setter, init accessors included, and no field the compiler keeps its value in.</summary>
   static bool IsComputed(IPropertySymbol property) =>
      property.SetMethod is null
      && !property.ContainingType.GetMembers().OfType<IFieldSymbol>().Any(it => SymbolEqualityComparer.Default.Equals(it.AssociatedSymbol, property));

   /// <summary>
   /// Whether the constructor Compze's serializer creates a <paramref name="type"/> with takes a parameter named as <paramref name="property"/>,<br/>
   /// ignoring case, which the serializer passes the property's value, so that what the property computes from is read back. An abstract<br/>
   /// class is created as a class derived from it, whose constructor this can't tell, so its properties count as set.
   /// </summary>
   static bool IsSetThroughTheConstructorTheSerializerCalls(IPropertySymbol property, INamedTypeSymbol type) =>
      type.IsAbstract
      || TheConstructorTheSerializerCalls(type) is {} constructor && constructor.Parameters.Any(it => string.Equals(it.Name, property.Name, StringComparison.OrdinalIgnoreCase));

   /// <summary>
   /// The constructor Compze's serializer creates a <paramref name="type"/> with: the one marked with System.Text.Json's <c>JsonConstructor</c>;<br/>
   /// else one that takes nothing, public or not; else the one public constructor, if there is only one.
   /// </summary>
   static IMethodSymbol? TheConstructorTheSerializerCalls(INamedTypeSymbol type)
   {
      var constructors = type.InstanceConstructors.Where(it => !it.Parameters.Any(parameter => SymbolEqualityComparer.Default.Equals(parameter.Type, type))).ToList();
      var publicOnes = constructors.Where(it => it.DeclaredAccessibility == Accessibility.Public).ToList();
      return constructors.FirstOrDefault(it => it.GetAttributes().Any(attribute => attribute.AttributeClass?.ToDisplayString() == "System.Text.Json.Serialization.JsonConstructorAttribute"))
          ?? constructors.FirstOrDefault(it => it.Parameters.Length == 0)
          ?? (publicOnes.Count == 1 ? publicOnes[0] : null);
   }

   static string TheParameterNameFor(IPropertySymbol property) => char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1);
}
