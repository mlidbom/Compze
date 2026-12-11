using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>Warns when a taggregate's tevent implements an interface property whose value can be lost when Compze's serializer reads it back.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventPropertyAnalyzer : DiagnosticAnalyzer
{
   //review-naming: CompzeTeventive0016, new: the id of the warning, after the other warnings of the structure of a taggregate's tevents.
   const string ItIsNotReadBack = "A tevent class's property is not read back when a stored or sent tevent is read";

   static readonly DiagnosticDescriptor IsImplementedExplicitlySoNotWritten = TeventStructureRule.Warning(
      "CompzeTeventive0016",
      ItIsNotReadBack,
      "'{0}' implements '{1}' explicitly, so Compze's serializer never writes it. Its value can be lost when a stored or sent tevent is read. {2}");

   static readonly DiagnosticDescriptor IsComputedSoNotReadBack = TeventStructureRule.Warning(
      "CompzeTeventive0016",
      ItIsNotReadBack,
      "'{0}' implements '{1}' with a computed getter. Compze's serializer writes it but cannot restore its value through a setter, backing field or constructor parameter. Its value can be lost when a stored or sent tevent is read. {2}");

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
         compilation.RegisterSyntaxNodeAction(property => Check(property, tevents), SyntaxKind.PropertyDeclaration, SyntaxKind.IndexerDeclaration);
      });
   }

   static void Check(SyntaxNodeAnalysisContext context, TaggregateTevents tevents)
   {
      var declaration = (BasePropertyDeclarationSyntax)context.Node;
      if(context.SemanticModel.GetDeclaredSymbol(declaration, context.CancellationToken) is not IPropertySymbol property
         || property.PartialImplementationPart is not null
         || !tevents.IsATeventClass(property.ContainingType)) return;

      var rule = RuleFor(property);
      if(rule is null || InterfacePropertyImplementedBy(property, tevents) is not {} implemented) return;
      if(TeventPropertyGetter.ReadsOnlyConstantsOrStoredProperties(declaration, property.ContainingType, context)) return;

      var fix = implemented.Name == property.ContainingType.Name
                   ? $"Store the value in a public get-only auto-property with a different name from '{implemented.Name}' and return it from the explicit getter."
                   : $"Store the value in a public get-only auto-property set by the constructor, such as 'public {Display.Of(implemented.Type)} {implemented.Name} {{ get; }} = {TheParameterNameFor(implemented)};'.";
      context.ReportDiagnostic(Diagnostic.Create(rule, property.Locations[0], Display.Of(property), Display.Of(implemented), fix));
   }

   static DiagnosticDescriptor? RuleFor(IPropertySymbol property)
   {
      if(property.ExplicitInterfaceImplementations.Length > 0) return IsImplementedExplicitlySoNotWritten;
      // An abstract tevent is read back through a derived class's constructor.
      if(property.ContainingType.IsAbstract || PropertiesTheSerializerReadsBack.CanRestoreValue(property, property.ContainingType)) return null;
      return IsComputedSoNotReadBack;
   }

   static IPropertySymbol? InterfacePropertyImplementedBy(IPropertySymbol property, TaggregateTevents tevents) =>
      property.ContainingType.AllInterfaces
              .Where(tevents.IsATeventInterface)
              .SelectMany(it => it.GetMembers().OfType<IPropertySymbol>())
              .FirstOrDefault(it => SymbolEqualityComparer.Default.Equals(property.PartialDefinitionPart ?? property, property.ContainingType.FindImplementationForInterfaceMember(it)));

   static string TheParameterNameFor(IPropertySymbol property) => char.ToLowerInvariant(property.Name[0]) + property.Name.Substring(1);
}
