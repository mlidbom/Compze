using System.Collections.Immutable;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a tevent interface that breaks the structure of a taggregate's tevent hierarchy: each tevent the taggregate publishes<br/>
/// is a level of its hierarchy, nested in the level it extends, and extends no other taggregate's.
/// </summary>
/// <remarks>
/// A tevent hierarchy declared in one place, each level nested in the one it extends, shows everything its taggregate publishes, and<br/>
/// nothing it doesn't: a subscriber to a level gets exactly the tevents below it, and a tevent's name, read from the root down, says<br/>
/// what it is. A tevent interface declared elsewhere that extends a level makes that level's subscribers get tevents the taggregate<br/>
/// never published.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventInterfaceAnalyzer : DiagnosticAnalyzer
{
   static readonly DiagnosticDescriptor ExtendsALevelFromOutsideTheHierarchy = TeventStructureRule.Warning(
      "CompzeTeventive0001",
      "A tevent interface extends a level of a taggregate's tevent hierarchy from outside it",
      "'{0}' extends '{1}', a level of the tevent hierarchy rooted in '{2}', without being nested in it. Each tevent a taggregate publishes is declared in its hierarchy, nested in the level it extends, so that the hierarchy shows in one place everything the taggregate publishes, and nothing it doesn't. If that taggregate publishes '{0}', nest it in '{1}'. If something else publishes it, it is no tevent of that taggregate: root it in a tevent hierarchy of its own, and have a subscriber that wants both subscribe to both.");

   static readonly DiagnosticDescriptor DoesNotExtendTheLevelItIsNestedIn = TeventStructureRule.Warning(
      "CompzeTeventive0002",
      "An interface nested in a level of a taggregate's tevent hierarchy doesn't extend that level",
      "'{0}' is nested in '{1}', a level of a taggregate's tevent hierarchy, without extending it. Each level extends the level it is nested in, so that a subscriber to '{1}' gets '{0}' too, and the name of '{0}', read from the root down, says what it is. If '{0}' is a '{1}', make it extend '{1}'. If it isn't, move it to the level it is.");

   static readonly DiagnosticDescriptor ExtendsAnotherTaggregatesHierarchy = TeventStructureRule.Warning(
      "CompzeTeventive0003",
      "A tevent interface extends the tevent hierarchy of another taggregate",
      "'{0}' extends '{1}', of the tevent hierarchy rooted in '{2}', which is another taggregate's. A taggregate's tevent interfaces are extended only by its own tevents, and by those of a taggregate that inherits it: a subscriber to the tevents of '{2}' would get tevents that taggregate never published. If the two taggregates have something in common, declare it in the hierarchy of each, or make it a shared tomponent of each.");

   static readonly DiagnosticDescriptor ExtendsARootWhereNoTaggregateInheritsItsTaggregate = TeventStructureRule.Warning(
      "CompzeTeventive0008",
      "A tevent interface extends the root of a taggregate's tevent hierarchy where no taggregate inherits that taggregate",
      "'{0}' extends '{1}', the root of a taggregate's tevent hierarchy, from outside it, as only the root of the own tevents of a taggregate that inherits that taggregate does, and no taggregate in this assembly inherits it. If the taggregate whose tevents '{1}' roots publishes '{0}', nest '{0}' in '{1}'. If '{0}' roots the tevents of a taggregate that inherits that one, declare that taggregate in this assembly, beside its tevents. If something else publishes '{0}', root it in a tevent hierarchy of its own.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
      [ExtendsALevelFromOutsideTheHierarchy, DoesNotExtendTheLevelItIsNestedIn, ExtendsAnotherTaggregatesHierarchy, ExtendsARootWhereNoTaggregateInheritsItsTaggregate];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.Of(compilation.Compilation) is not {} tevents) return;
         var taggregatesInheritingOthers = TaggregatesInheritingOthers.Of(compilation.Compilation);
         compilation.RegisterSyntaxNodeAction(declaration => new Check(declaration, tevents, taggregatesInheritingOthers).Run(),
                                              SyntaxKind.InterfaceDeclaration);
      });
   }

   /// <summary>The check of one declaration of an interface: of the interface it is nested in, and of each base it declares.</summary>
   sealed class Check
   {
      readonly SyntaxNodeAnalysisContext _context;
      readonly TaggregateTevents _tevents;
      readonly TaggregatesInheritingOthers? _taggregatesInheritingOthers;
      readonly InterfaceDeclarationSyntax _declaration;
      readonly INamedTypeSymbol? _interface;

      internal Check(SyntaxNodeAnalysisContext context, TaggregateTevents tevents, TaggregatesInheritingOthers? taggregatesInheritingOthers)
      {
         _context = context;
         _tevents = tevents;
         _taggregatesInheritingOthers = taggregatesInheritingOthers;
         _declaration = (InterfaceDeclarationSyntax)context.Node;
         _interface = context.SemanticModel.GetDeclaredSymbol(_declaration, context.CancellationToken);
      }

      internal void Run()
      {
         if(_interface is null) return;

         if(_tevents.TheTeventInterfaceItIsNestedIn(_interface) is {} level) CheckAsNestedIn(level);
         else if(_tevents.IsATeventInterface(_interface)) CheckAsARoot();
      }

      void CheckAsNestedIn(INamedTypeSymbol level)
      {
         if(!ExtendsDirectly(level))
         {
            if(IsTheFirstDeclaration) Report(DoesNotExtendTheLevelItIsNestedIn, _declaration.Identifier.GetLocation(), _interface!, level);
            return;
         }

         var rootsOfTheLevel = _tevents.RootsOf(level);
         foreach(var (syntax, teventInterface) in TheTeventInterfacesItDeclaresAsBases())
         {
            if(_tevents.RootsOf(teventInterface).FirstOrDefault(root => !rootsOfTheLevel.Contains(root, SymbolEqualityComparer.Default)) is {} anotherTaggregatesRoot)
               Report(ExtendsAnotherTaggregatesHierarchy, syntax.GetLocation(), _interface!, teventInterface, anotherTaggregatesRoot);
         }
      }

      void CheckAsARoot()
      {
         var rootsItExtends = new List<INamedTypeSymbol>();
         foreach(var (syntax, teventInterface) in TheTeventInterfacesItDeclaresAsBases())
         {
            if(_tevents.IsALevel(teventInterface))
               Report(ExtendsALevelFromOutsideTheHierarchy, syntax.GetLocation(), _interface!, teventInterface, TheRootOf(teventInterface));
            else if(rootsItExtends.FirstOrDefault(other => !IsInOneHierarchy(teventInterface, other)) is not null)
               Report(ExtendsAnotherTaggregatesHierarchy, syntax.GetLocation(), _interface!, teventInterface, teventInterface);
            else
            {
               rootsItExtends.Add(teventInterface);
               if(_taggregatesInheritingOthers?.AnyInheritsTheTaggregateOf(teventInterface) != true)
                  Report(ExtendsARootWhereNoTaggregateInheritsItsTaggregate, syntax.GetLocation(), _interface!, teventInterface);
            }
         }
      }

      bool ExtendsDirectly(INamedTypeSymbol level) => _interface!.Interfaces.Any(it => SymbolEqualityComparer.Default.Equals(it.OriginalDefinition, level.OriginalDefinition));

      /// <summary>Whether this is the first of the declarations of a partial interface, so that what concerns the whole interface is reported once.</summary>
      bool IsTheFirstDeclaration => _interface!.DeclaringSyntaxReferences.FirstOrDefault()?.GetSyntax(_context.CancellationToken) == _declaration;

      /// <summary>The tevent interfaces this declaration lists as bases, each with the syntax that names it.</summary>
      IEnumerable<(BaseTypeSyntax Syntax, INamedTypeSymbol TeventInterface)> TheTeventInterfacesItDeclaresAsBases() =>
         (_declaration.BaseList?.Types ?? default)
        .Select(syntax => (Syntax: syntax, Type: _context.SemanticModel.GetTypeInfo(syntax.Type, _context.CancellationToken).Type as INamedTypeSymbol))
        .Where(it => _tevents.IsATeventInterface(it.Type))
        .Select(it => (it.Syntax, it.Type!));

      INamedTypeSymbol TheRootOf(INamedTypeSymbol level) => _tevents.TheMostDerivedOf(_tevents.RootsOf(level)) ?? level;

      static bool IsInOneHierarchy(INamedTypeSymbol root, INamedTypeSymbol other) =>
         TaggregateTevents.IsOrExtends(root, other) || TaggregateTevents.IsOrExtends(other, root);

      void Report(DiagnosticDescriptor rule, Location location, params ISymbol[] symbols) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, location, symbols.Select(Display.Of).ToArray<object>()));
   }
}
