using System.Collections.Immutable;
using System.Linq;
using Compze.Tessaging.Abstractions.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Tessaging.Abstractions.Analyzers;

/// <summary>
/// Warns of a tevent class, of any tevent hierarchy, that doesn't declare exactly one tevent interface, and of one whose tevent<br/>
/// interface doesn't extend the one the class it derives from declares.
/// </summary>
/// <remarks>
/// Subscribers get tevents by their interfaces, so what a tevent is, its interface says in full: its class only implements it.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventClassAnalyzer : DiagnosticAnalyzer
{
   const string ExactlyOneTeventInterface = "A tevent class doesn't declare exactly one tevent interface";
   const string WhyExactlyOne = "Subscribers get tevents by their interfaces, so a tevent's interface says in full what it is, and its class only implements it.";

   static readonly DiagnosticDescriptor DeclaresNoTeventInterface = TeventStructureRule.Warning(
      "CompzeTeventive0011",
      ExactlyOneTeventInterface,
      $"'{{0}}' declares no tevent interface: it is a tevent only through '{{1}}', the class it derives from. A tevent class declares exactly one tevent interface. {WhyExactlyOne} What '{{0}}' is apart from '{{1}}' no subscriber can tell. Declare a tevent interface that extends the one '{{1}}' implements, and have '{{0}}' implement it.");

   static readonly DiagnosticDescriptor DeclaresMoreThanOneTeventInterface = TeventStructureRule.Warning(
      "CompzeTeventive0011",
      ExactlyOneTeventInterface,
      $"'{{0}}' declares {{1}} tevent interfaces: {{2}}. A tevent class declares exactly one tevent interface. {WhyExactlyOne} Declared on a class, what they are together is said by the class alone. Declare one tevent interface that extends them, and have '{{0}}' implement it.");

   static readonly DiagnosticDescriptor ItsTeventInterfaceDoesNotExtendItsBaseClasses = TeventStructureRule.Warning(
      "CompzeTeventive0012",
      "A tevent class's tevent interface doesn't extend the tevent interface of the class it derives from",
      "'{0}' implements '{1}', which doesn't extend '{2}', the tevent interface of '{3}', the class '{0}' derives from. A tevent class's tevent interface extends that of the class it derives from, so that what the class is by deriving from it, its interface says too, and a subscriber to '{2}' gets it through its interface. Have '{1}' extend '{2}', or derive '{0}' from the class that implements the tevent interface '{1}' extends.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
      [DeclaresNoTeventInterface, DeclaresMoreThanOneTeventInterface, ItsTeventInterfaceDoesNotExtendItsBaseClasses];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TeventHierarchies.Of(compilation.Compilation) is not {} hierarchies) return;
         compilation.RegisterSymbolAction(type => new CheckOfTheClass(type, hierarchies).Run(), SymbolKind.NamedType);
      });
   }

   /// <summary>The checks of one class or struct that implements a tevent interface.</summary>
   sealed class CheckOfTheClass
   {
      readonly SymbolAnalysisContext _context;
      readonly TeventHierarchies _hierarchies;
      readonly INamedTypeSymbol _type;

      internal CheckOfTheClass(SymbolAnalysisContext context, TeventHierarchies hierarchies)
      {
         _context = context;
         _hierarchies = hierarchies;
         _type = (INamedTypeSymbol)context.Symbol;
      }

      internal void Run()
      {
         if(_type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || _hierarchies.IsCompzes(_type) || !_type.AllInterfaces.Any(_hierarchies.IsATeventInterface)) return;

         var declared = _hierarchies.TheTeventInterfacesDeclaredBy(_type);
         if(declared.Count == 1) CheckItsTeventInterfaceExtendsItsBaseClasses(declared[0]);
         else if(declared.Count > 1)
            Report(DeclaresMoreThanOneTeventInterface, Display.Of(_type), declared.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), string.Join(", ", declared.Select(it => $"'{Display.Of(it)}'")));
         else if(_type.BaseType is {} baseClass && !_hierarchies.IsCompzes(baseClass))
            Report(DeclaresNoTeventInterface, Display.Of(_type), Display.Of(baseClass));
      }

      /// <summary>
      /// Checks that <paramref name="teventInterface"/> extends the tevent interface of the nearest class the class derives from that<br/>
      /// declares one. Not where that class is Compze's own, whose interface is Compze's, nor where it declares several, which is warned<br/>
      /// of at that class.
      /// </summary>
      void CheckItsTeventInterfaceExtendsItsBaseClasses(INamedTypeSymbol teventInterface)
      {
         for(var baseClass = _type.BaseType; baseClass is not null && !_hierarchies.IsCompzes(baseClass); baseClass = baseClass.BaseType)
         {
            var declaredByTheBaseClass = _hierarchies.TheTeventInterfacesDeclaredBy(baseClass);
            if(declaredByTheBaseClass.Count == 0) continue;
            if(declaredByTheBaseClass.Count == 1 && !TeventHierarchies.Extends(teventInterface, declaredByTheBaseClass[0]))
               Report(ItsTeventInterfaceDoesNotExtendItsBaseClasses, Display.Of(_type), Display.Of(teventInterface), Display.Of(declaredByTheBaseClass[0]), Display.Of(baseClass));
            return;
         }
      }

      void Report(DiagnosticDescriptor rule, params object[] arguments) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, _type.Locations[0], arguments));
   }
}
