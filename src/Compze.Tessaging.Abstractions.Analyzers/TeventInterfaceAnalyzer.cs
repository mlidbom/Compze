using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using Compze.Tessaging.Abstractions.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Tessaging.Abstractions.Analyzers;

/// <summary>
/// Warns of a tevent interface that breaks the structure of every tevent hierarchy, a taggregate's or any other: one root per<br/>
/// hierarchy; every other tevent interface of it nested in the root; a nested tevent interface implementing the one it is nested in;<br/>
/// no root without levels nested in it; and a tevent interface extending only tevent interfaces of its own hierarchy, or of one its<br/>
/// root inherits.
/// </summary>
/// <remarks>
/// Tevents are about something, which their root names: the tevents about it declared in one place, nested in that root, each in the<br/>
/// level it is a kind of, show everything there is to hear about it, and nothing else. A subscriber to a level gets exactly the tevents<br/>
/// below it, and a tevent's name, read from the root down, says what it is.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventInterfaceAnalyzer : DiagnosticAnalyzer
{
   static readonly DiagnosticDescriptor IsNotNestedInItsRoot = TeventStructureRule.Warning(
      "CompzeTeventive0001",
      "A tevent interface other than its hierarchy's root is not nested in the root",
      "'{0}' extends '{1}', a level of the tevent hierarchy rooted in '{2}', without being nested in '{2}'. Every tevent interface of a hierarchy except its root is nested in the root, in the level it extends, so that the root shows in one place every tevent about what it names, and nothing else. If '{0}' is one of those tevents, nest it in '{1}'. If it is about something else, root it in a tevent hierarchy of its own, and have a subscriber that wants both subscribe to both.");

   static readonly DiagnosticDescriptor DoesNotImplementTheTeventInterfaceItIsNestedIn = TeventStructureRule.Warning(
      "CompzeTeventive0002",
      "A tevent interface nested in a tevent interface doesn't implement it",
      "'{0}' is nested in '{1}', a tevent interface, without implementing it. A tevent interface nested in another implements it, directly or through another level, so that a subscriber to '{1}' gets it, and its name, read from the root down, says what it is. Have '{0}' extend '{1}', or a level below it.");

   static readonly DiagnosticDescriptor ExtendsAHierarchyItsRootNeitherIsNorInherits = TeventStructureRule.Warning(
      "CompzeTeventive0003",
      "A tevent interface extends a tevent interface of a hierarchy its own neither is nor inherits",
      "'{0}' extends '{1}', a tevent interface of the hierarchy rooted in '{2}', which is neither the hierarchy of '{0}' nor one its root inherits. A tevent interface directly extends only tevent interfaces of its own hierarchy, or of a hierarchy its root inherits; Compze's own interfaces don't count. Otherwise a subscriber to the tevents of '{2}' gets tevents that aren't about what '{2}' names. If the two have something in common, declare it in each hierarchy, or make it a shared tomponent of each.");

   const string OneRootPerHierarchy = "A tevent hierarchy doesn't have exactly one root, which directly extends Compze's base tevent interfaces or one other hierarchy's root";
   const string WhatTheRootExtends = "The root of a tevent hierarchy, and it alone, directly extends one of Compze's base tevent interfaces, such as ITevent, IExactlyOnceTevent or ITaggregateTevent, or the root of the one hierarchy it inherits, so that every tevent of the hierarchy is read from that root.";

   static readonly DiagnosticDescriptor ALevelExtendsWhatItIsThroughItsRootAlready = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerHierarchy,
      $"'{{0}}' is nested in '{{1}}', a tevent interface, yet directly extends '{{2}}', which it is through '{{1}}' already, as only the root of a tevent hierarchy does. {WhatTheRootExtends} Remove '{{2}}' from what '{{0}}' extends.");

   static readonly DiagnosticDescriptor ARootExtendsAnotherRootAndWhatItIsThroughItAlready = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerHierarchy,
      $"'{{0}}' extends '{{1}}', the root of another tevent hierarchy, and directly '{{2}}' too, which it is through '{{1}}' already. {WhatTheRootExtends} Remove '{{2}}' from what '{{0}}' extends.");

   static readonly DiagnosticDescriptor ARootExtendsWhatItIsAlready = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerHierarchy,
      $"'{{0}}' directly extends '{{1}}', though it is a '{{1}}' already, through '{{2}}'. {WhatTheRootExtends} Remove '{{1}}' from what '{{0}}' extends.");

   static readonly DiagnosticDescriptor ARootExtendsTheRootsOfTwoHierarchies = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerHierarchy,
      "'{0}' extends '{1}' and '{2}', the roots of two tevent hierarchies. The root of a hierarchy extends the root of one other hierarchy at most: the one whose tevents are about what it is a kind of. Every tevent of '{0}' reaches the subscribers of both. Have '{0}' extend the root of the one hierarchy it is a kind of, and no other. Where its tevents have something to tell the subscribers of the other, have them subscribe to its tevents too.");

   static readonly DiagnosticDescriptor ARootExtendsNeitherABaseTeventInterfaceNorAnotherRoot = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerHierarchy,
      $"'{{0}}' is nested in no tevent interface, so it is the root of a tevent hierarchy, yet it directly extends neither one of Compze's base tevent interfaces nor the root of another hierarchy. {WhatTheRootExtends} If '{{0}}' roots tevents about something, have it extend one of Compze's base tevent interfaces, or the root of the hierarchy whose tevents are about what it is a kind of. If it is a tevent of a hierarchy, nest it in that hierarchy's root, in the level it is a kind of.");

   const string NoRootWithoutLevels = "The root of a tevent hierarchy has no levels nested in it";

   static readonly DiagnosticDescriptor ARootHasNoLevels = TeventStructureRule.Warning(
      "CompzeTeventive0010",
      NoRootWithoutLevels,
      "'{0}' is the root of a tevent hierarchy, yet no tevent interface is nested in it. Tevents are about something, which their root names, and every tevent about it is nested in the root, even when there is only one, so that the root shows in one place every tevent about it, and the next one has its place. If '{0}' names what its tevents are about, nest them in it. If '{0}' is itself a tevent about something, nest it in a root named for that something.");

   static readonly DiagnosticDescriptor ARootExtendingAnotherHasNoLevels = TeventStructureRule.Warning(
      "CompzeTeventive0010",
      NoRootWithoutLevels,
      "'{0}' extends '{1}', the root of a tevent hierarchy, from outside it, and no tevent interface is nested in it. Only the root of a hierarchy whose tevents are about a kind of what '{1}' names extends '{1}', and those tevents are nested in it. If '{0}' is a tevent about what '{1}' names, nest '{0}' in '{1}'. If '{0}' roots the tevents about a kind of it, nest those tevents in '{0}'. If it is about something else, root it in a tevent hierarchy of its own.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
   [
      IsNotNestedInItsRoot, DoesNotImplementTheTeventInterfaceItIsNestedIn, ExtendsAHierarchyItsRootNeitherIsNorInherits,
      ALevelExtendsWhatItIsThroughItsRootAlready, ARootExtendsAnotherRootAndWhatItIsThroughItAlready, ARootExtendsWhatItIsAlready,
      ARootExtendsTheRootsOfTwoHierarchies, ARootExtendsNeitherABaseTeventInterfaceNorAnotherRoot, ARootHasNoLevels, ARootExtendingAnotherHasNoLevels
   ];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TeventHierarchies.Of(compilation.Compilation) is not {} hierarchies) return;
         compilation.RegisterSymbolAction(type => new CheckOfTheInterface(type, hierarchies).Run(), SymbolKind.NamedType);
         compilation.RegisterSyntaxNodeAction(declaration => new CheckOfTheBases(declaration, hierarchies).Run(), SyntaxKind.InterfaceDeclaration);
      });
   }

   /// <summary>The checks of an interface reported at its name: what it is nested in, what is nested in it, and, for a root, whether it extends one at all.</summary>
   sealed class CheckOfTheInterface
   {
      readonly SymbolAnalysisContext _context;
      readonly TeventHierarchies _hierarchies;
      readonly INamedTypeSymbol _interface;

      internal CheckOfTheInterface(SymbolAnalysisContext context, TeventHierarchies hierarchies)
      {
         _context = context;
         _hierarchies = hierarchies;
         _interface = (INamedTypeSymbol)context.Symbol;
      }

      internal void Run()
      {
         if(_interface.TypeKind != TypeKind.Interface) return;

         if(TheHierarchysTeventInterfaceItIsNestedIn is {} container)
         {
            if(_hierarchies.IsATeventInterface(_interface) && !TeventHierarchies.Extends(_interface, container))
               Report(DoesNotImplementTheTeventInterfaceItIsNestedIn, _interface, container);
         }
         else if(_hierarchies.IsARoot(_interface) && !ExtendsALevel) CheckAsARoot();
      }

      void CheckAsARoot()
      {
         var rootsItExtends = _interface.Interfaces.Where(_hierarchies.IsAHierarchysTeventInterface).ToList();
         if(rootsItExtends.Count == 0 && !_interface.Interfaces.Any(_hierarchies.IsCompzesBaseTeventInterface))
            Report(ARootExtendsNeitherABaseTeventInterfaceNorAnotherRoot, _interface);

         if(!HasATeventInterfaceNestedIn(_interface))
         {
            if(rootsItExtends.Count > 0) Report(ARootExtendingAnotherHasNoLevels, _interface, rootsItExtends[0]);
            else Report(ARootHasNoLevels, _interface);
         }
      }

      INamedTypeSymbol? TheHierarchysTeventInterfaceItIsNestedIn =>
         _interface.ContainingType is {} container && _hierarchies.IsATeventInterface(container) && !_hierarchies.IsCompzes(container) ? container : null;

      /// <summary>Whether it extends a level, as no root does: that is warned of at the level it extends, as a tevent declared outside its root.</summary>
      bool ExtendsALevel => _interface.Interfaces.Any(it => _hierarchies.IsAHierarchysTeventInterface(it) && _hierarchies.IsWithinAHierarchy(it));

      bool HasATeventInterfaceNestedIn(INamedTypeSymbol type) =>
         type.GetTypeMembers().Any(it => _hierarchies.IsATeventInterface(it) || HasATeventInterfaceNestedIn(it));

      void Report(DiagnosticDescriptor rule, params ISymbol[] symbols) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, _interface.Locations[0], symbols.Select(Display.Of).ToArray<object>()));
   }

   /// <summary>The checks of the bases one declaration of an interface lists, each reported at the base it concerns.</summary>
   sealed class CheckOfTheBases
   {
      readonly SyntaxNodeAnalysisContext _context;
      readonly TeventHierarchies _hierarchies;
      readonly InterfaceDeclarationSyntax _declaration;
      readonly INamedTypeSymbol? _interface;

      internal CheckOfTheBases(SyntaxNodeAnalysisContext context, TeventHierarchies hierarchies)
      {
         _context = context;
         _hierarchies = hierarchies;
         _declaration = (InterfaceDeclarationSyntax)context.Node;
         _interface = context.SemanticModel.GetDeclaredSymbol(_declaration, context.CancellationToken);
      }

      internal void Run()
      {
         if(_interface is null || !_hierarchies.IsATeventInterface(_interface) || _hierarchies.IsCompzes(_interface)) return;

         if(_hierarchies.TheTeventInterfaceItIsWithin(_interface) is {} container)
         {
            if(IsALevelOf(container)) CheckAsALevelOf(container);
         }
         else if(_hierarchies.IsARoot(_interface)) CheckAsARoot();
      }

      /// <summary>
      /// Whether the interface is a level within <paramref name="container"/>: one nested in it that doesn't implement it is warned of<br/>
      /// at its name, and its bases tell nothing more.
      /// </summary>
      bool IsALevelOf(INamedTypeSymbol container) =>
         !SymbolEqualityComparer.Default.Equals(_interface!.ContainingType, container) || TeventHierarchies.Extends(_interface!, container);

      void CheckAsALevelOf(INamedTypeSymbol container)
      {
         var rootsOfItsHierarchy = _hierarchies.RootsOf(container);
         foreach(var (syntax, @base) in TheBases())
         {
            if(_hierarchies.IsCompzesBaseTeventInterface(@base) && TeventHierarchies.Extends(container, @base))
               Report(ALevelExtendsWhatItIsThroughItsRootAlready, syntax, _interface!, container, @base);
            else if(_hierarchies.IsAHierarchysTeventInterface(@base)
                 && _hierarchies.RootsOf(@base).FirstOrDefault(root => !rootsOfItsHierarchy.Contains(root, SymbolEqualityComparer.Default)) is {} rootOfAnotherHierarchy)
               Report(ExtendsAHierarchyItsRootNeitherIsNorInherits, syntax, _interface!, @base, rootOfAnotherHierarchy);
         }
      }

      void CheckAsARoot()
      {
         var levels = TheBases().Where(it => _hierarchies.IsAHierarchysTeventInterface(it.Type) && _hierarchies.IsWithinAHierarchy(it.Type)).ToList();
         foreach(var (syntax, level) in levels) Report(IsNotNestedInItsRoot, syntax, _interface!, level, TheRootOf(level));
         if(levels.Count > 0) return;

         var roots = _interface!.Interfaces.Where(_hierarchies.IsAHierarchysTeventInterface).ToList();
         foreach(var (syntax, @base) in TheBases())
         {
            if(_hierarchies.IsCompzesBaseTeventInterface(@base))
               CheckTheBaseTeventInterface(syntax, @base, roots);
            else if(_hierarchies.IsAHierarchysTeventInterface(@base))
               CheckTheRoot(syntax, @base, roots);
         }
      }

      /// <summary>
      /// Checks <paramref name="baseTeventInterface"/>, one of Compze's base tevent interfaces: redundant where another root, or another of<br/>
      /// Compze's base tevent interfaces, that the root extends is one already. Otherwise it stands beside them, as one of Compze's own.
      /// </summary>
      void CheckTheBaseTeventInterface(BaseTypeSyntax syntax, INamedTypeSymbol baseTeventInterface, IReadOnlyList<INamedTypeSymbol> roots)
      {
         if(roots.FirstOrDefault(root => TeventHierarchies.Extends(root, baseTeventInterface)) is {} root)
            Report(ARootExtendsAnotherRootAndWhatItIsThroughItAlready, syntax, _interface!, root, baseTeventInterface);
         else if(_interface!.Interfaces.FirstOrDefault(other => _hierarchies.IsCompzesBaseTeventInterface(other) && TeventHierarchies.Extends(other, baseTeventInterface)) is {} other)
            Report(ARootExtendsWhatItIsAlready, syntax, _interface!, baseTeventInterface, other);
      }

      /// <summary>Checks <paramref name="root"/>, another hierarchy's root: one other root at most, and none that another one extends.</summary>
      void CheckTheRoot(BaseTypeSyntax syntax, INamedTypeSymbol root, IReadOnlyList<INamedTypeSymbol> roots)
      {
         if(roots.FirstOrDefault(other => TeventHierarchies.Extends(other, root)) is {} rootThatExtendsIt)
            Report(ARootExtendsWhatItIsAlready, syntax, _interface!, root, rootThatExtendsIt);
         else if(roots.TakeWhile(other => !SymbolEqualityComparer.Default.Equals(other, root))
                      .FirstOrDefault(other => !TeventHierarchies.Extends(root, other)) is {} anotherHierarchysRoot)
            Report(ARootExtendsTheRootsOfTwoHierarchies, syntax, _interface!, anotherHierarchysRoot, root);
      }

      /// <summary>The types this declaration lists as bases, each with the syntax that names it.</summary>
      IEnumerable<(BaseTypeSyntax Syntax, INamedTypeSymbol Type)> TheBases() =>
         (_declaration.BaseList?.Types ?? default)
        .Select(syntax => (Syntax: syntax, Type: _context.SemanticModel.GetTypeInfo(syntax.Type, _context.CancellationToken).Type as INamedTypeSymbol))
        .Where(it => it.Type is not null)
        .Select(it => (it.Syntax, it.Type!));

      INamedTypeSymbol TheRootOf(INamedTypeSymbol level) => TeventHierarchies.TheMostDerivedOf(_hierarchies.RootsOf(level)) ?? level;

      void Report(DiagnosticDescriptor rule, BaseTypeSyntax at, params ISymbol[] symbols) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, at.GetLocation(), symbols.Select(Display.Of).ToArray<object>()));
   }
}
