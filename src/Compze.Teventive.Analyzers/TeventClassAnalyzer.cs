using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a class or struct that implements a taggregate's tevent interfaces without being one of that taggregate's tevent<br/>
/// classes, each of which derives from Compze's <c>TaggregateTevent</c> through the class that implements the root of the<br/>
/// taggregate's tevents, in the assembly that declares the root; and of a tevent class that doesn't declare exactly one tevent<br/>
/// interface, extending the one the class it derives from declares.
/// </summary>
/// <remarks>
/// A taggregate publishes only instances of its own tevent classes. An instance of any other class that implements its tevent<br/>
/// interfaces notifies the subscribers of those tevents of something that never happened to the taggregate. And subscribers get<br/>
/// tevents by their interfaces, so what a tevent is, its interface says in full: its class only implements it.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventClassAnalyzer : DiagnosticAnalyzer
{
   static readonly DiagnosticDescriptor InvalidTeventClassHierarchy = TeventStructureRule.Warning(
      "CompzeTeventive0004",
      "A class implements a taggregate's tevent without being one of that taggregate's tevent classes",
      "'{0}' implements '{1}', a tevent of the taggregate whose tevents '{2}' roots, without being one of that taggregate's tevent classes, which derive from {3}. Only the taggregate publishes its tevents, as instances of its own tevent classes: an instance of any other class notifies every subscriber of '{1}' of something that never happened to that taggregate. If the taggregate is to publish '{0}', derive it from {3}. If it stands in for the taggregate's tevent in a test, have the taggregate publish the real one. If something else publishes it, root it in a tevent hierarchy of its own.");

   static readonly DiagnosticDescriptor TeventAssemblyMismatch = TeventStructureRule.Warning(
      "CompzeTeventive0005",
      "A tevent class is declared in another assembly than its taggregate's tevent interfaces",
      "'{0}' implements '{1}', a tevent of the taggregate whose tevents '{2}' roots, which is declared in the assembly {3}. A taggregate's tevents, their interfaces and their classes, are declared in one assembly, so that one place shows everything the taggregate publishes. Move '{0}' to {3}. If something in this assembly publishes it, it is no tevent of that taggregate: root it in a tevent hierarchy of its own.");

   const string SingleTeventInterfaceRequirement = "A tevent class doesn't declare exactly one tevent interface";
   const string SingleTeventInterfaceRationale = "Subscribers get tevents by their interfaces, so a tevent's interface says in full what it is, and its class only implements it.";

   static readonly DiagnosticDescriptor MissingTeventInterface = TeventStructureRule.Warning(
      "CompzeTeventive0011",
      SingleTeventInterfaceRequirement,
      $"'{{0}}' declares no tevent interface: it is a tevent only through '{{1}}', the class it derives from. A tevent class declares exactly one tevent interface. {SingleTeventInterfaceRationale} What '{{0}}' is apart from '{{1}}' no subscriber can tell. Declare a tevent interface that extends the one '{{1}}' implements, and have '{{0}}' implement it.");

   static readonly DiagnosticDescriptor MultipleTeventInterfaces = TeventStructureRule.Warning(
      "CompzeTeventive0011",
      SingleTeventInterfaceRequirement,
      $"'{{0}}' declares {{1}} tevent interfaces: {{2}}. A tevent class declares exactly one tevent interface. {SingleTeventInterfaceRationale} Declared on a class, what they are together is said by the class alone. Declare one tevent interface that extends them, and have '{{0}}' implement it.");

   static readonly DiagnosticDescriptor IncompatibleBaseTeventInterface = TeventStructureRule.Warning(
      "CompzeTeventive0012",
      "A tevent class's tevent interface doesn't extend the tevent interface of the class it derives from",
      "'{0}' implements '{1}', which doesn't extend '{2}', the tevent interface of '{3}', the class '{0}' derives from. A tevent class's tevent interface extends that of the class it derives from, so that what the class is by deriving from it, its interface says too, and a subscriber to '{2}' gets it through its interface. Have '{1}' extend '{2}', or derive '{0}' from the class that implements the tevent interface '{1}' extends.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
   [
      InvalidTeventClassHierarchy, TeventAssemblyMismatch, MissingTeventInterface, MultipleTeventInterfaces,
      IncompatibleBaseTeventInterface
   ];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.FromCompilation(compilation.Compilation) is not {} tevents) return;
         var rootTeventClasses = new RootTeventClasses(tevents);
         compilation.RegisterSymbolAction(type => new TeventClassAnalysis(type, tevents, rootTeventClasses).Run(), SymbolKind.NamedType);
      });
   }

   /// <summary>The checks of one class or struct that implements a taggregate's tevent interfaces.</summary>
   sealed class TeventClassAnalysis
   {
      readonly SymbolAnalysisContext _context;
      readonly TaggregateTevents _tevents;
      readonly RootTeventClasses _rootTeventClasses;
      readonly INamedTypeSymbol _type;

      internal TeventClassAnalysis(SymbolAnalysisContext context, TaggregateTevents tevents, RootTeventClasses rootTeventClasses)
      {
         _context = context;
         _tevents = tevents;
         _rootTeventClasses = rootTeventClasses;
         _type = (INamedTypeSymbol)context.Symbol;
      }

      internal void Run()
      {
         if(_type.TypeKind is not (TypeKind.Class or TypeKind.Struct) || _tevents.GetRoots(_type).Count == 0) return;

         CheckHierarchyMembership();
         CheckTeventInterfaceCount();
      }

      void CheckHierarchyMembership()
      {
         foreach(var hierarchyRoot in _tevents.GetHierarchyRoots(_type))
         {
            var ownRoot = TaggregateTevents.FindMostDerivedRoot(_tevents.GetRoots(_type).Where(it => TaggregateTevents.IsOrExtends(it, hierarchyRoot)).ToList())
                       ?? hierarchyRoot;
            var teventInterface = _type.Interfaces.FirstOrDefault(it => _tevents.IsTaggregateTeventInterface(it) && TaggregateTevents.IsOrExtends(it, hierarchyRoot)) ?? ownRoot;
            if(!_tevents.IsTeventClassInHierarchy(_type, hierarchyRoot))
            {
               Report(InvalidTeventClassHierarchy, Display.Format(_type), Display.Format(teventInterface), Display.Format(ownRoot), GetRequiredBaseClassDescription(ownRoot, hierarchyRoot));
               return;
            }
            if(!SymbolEqualityComparer.Default.Equals(_type.ContainingAssembly, ownRoot.ContainingAssembly))
            {
               Report(TeventAssemblyMismatch, Display.Format(_type), Display.Format(teventInterface), Display.Format(ownRoot), ownRoot.ContainingAssembly.Name);
               return;
            }
         }
      }

      void CheckTeventInterfaceCount()
      {
         var declared = _tevents.GetDeclaredTeventInterfaces(_type);
         if(declared.Count == 1) CheckBaseTeventInterfaceCompatibility(declared[0]);
         else if(declared.Count > 1)
            Report(MultipleTeventInterfaces, Display.Format(_type), declared.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), string.Join(", ", declared.Select(it => $"'{Display.Format(it)}'")));
         else if(_type.BaseType is {} baseClass && !_tevents.IsCompzeSymbol(baseClass))
            Report(MissingTeventInterface, Display.Format(_type), Display.Format(baseClass));
      }

      /// <summary>
      /// Checks that <paramref name="teventInterface"/> extends the tevent interface of the nearest class <see cref="_type"/> derives from<br/>
      /// that declares one. Not where that class is Compze's own, such as <c>TaggregateTevent</c>, whose interface is Compze's, nor where<br/>
      /// it declares several, which is warned of at that class.
      /// </summary>
      void CheckBaseTeventInterfaceCompatibility(INamedTypeSymbol teventInterface)
      {
         for(var baseClass = _type.BaseType; baseClass is not null && !_tevents.IsCompzeSymbol(baseClass); baseClass = baseClass.BaseType)
         {
            var baseTeventInterfaces = _tevents.GetDeclaredTeventInterfaces(baseClass);
            if(baseTeventInterfaces.Count == 0) continue;
            if(baseTeventInterfaces.Count == 1 && !TaggregateTevents.Extends(teventInterface, baseTeventInterfaces[0]))
               Report(IncompatibleBaseTeventInterface, Display.Format(_type), Display.Format(teventInterface), Display.Format(baseTeventInterfaces[0]), Display.Format(baseClass));
            return;
         }
      }

      /// <summary>
      /// How the warning names the class to derive from: the one that implements <paramref name="ownRoot"/>, the root of the own tevents<br/>
      /// of the taggregate whose tevent the class implements, in the whole hierarchy <paramref name="hierarchyRoot"/> roots.
      /// </summary>
      string GetRequiredBaseClassDescription(INamedTypeSymbol ownRoot, INamedTypeSymbol hierarchyRoot) =>
         _rootTeventClasses.FindRootClass(ownRoot, hierarchyRoot, _type) is {} rootTeventClass
            ? $"'{Display.Format(rootTeventClass)}'"
            : $"the class that implements '{Display.Format(ownRoot)}'";

      void Report(DiagnosticDescriptor rule, params object[] arguments) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, _type.Locations[0], arguments));
   }
}
