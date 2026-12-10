using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a property of a taggregate's tevent class, implementing a property of its tevent interfaces, that Compze's serializer<br/>
/// can't read back: one implemented explicitly, which it never writes, and one computed, with no setter and no field the compiler<br/>
/// keeps its value in, which it writes and never reads.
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
      "'{0}' is computed: it has no setter, and no field the compiler keeps its value in, so Compze's serializer writes it and never reads it back. In every '{2}' read back from a tevent store or another endpoint it is computed again, from what was read: what it computes from that isn't read back, such as a private field, is lost. Make it a get-only auto-property set by the constructor, such as 'public {3} {4} {{ get; }} = {5};'.");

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
                  : IsComputed(implementation) ? IsComputedSoNotReadBack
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

   static string TheParameterNameFor(IPropertySymbol property) => char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1);
}
