using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a tevent interface that breaks the structure of a taggregate's tevents: one root per taggregate; every other tevent<br/>
/// interface of the taggregate nested in the root; a nested tevent interface implementing the one it is nested in; no root without<br/>
/// levels nested in it; and a taggregate's tevent interface extending only tevent interfaces of its own taggregate, or of one its<br/>
/// taggregate inherits.
/// </summary>
/// <remarks>
/// The tevents of a taggregate declared in one place, nested in their root, each in the level it is a kind of, show everything the<br/>
/// taggregate publishes, and nothing it doesn't: a subscriber to a level gets exactly the tevents below it, and a tevent's name, read<br/>
/// from the root down, says what it is. A tevent interface declared elsewhere that extends a level makes that level's subscribers get<br/>
/// tevents the taggregate never published.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventInterfaceAnalyzer : DiagnosticAnalyzer
{
   static readonly DiagnosticDescriptor IsNotNestedInItsRoot = TeventStructureRule.Warning(
      "CompzeTeventive0001",
      "A taggregate's tevent interface other than its root is not nested in the root",
      "'{0}' extends '{1}', a tevent of the taggregate whose tevents '{2}' roots, without being nested in '{2}'. Every tevent interface of a taggregate except its root is nested in the root, in the level it extends, so that the root shows in one place everything the taggregate publishes, and nothing it doesn't. If that taggregate publishes '{0}', nest it in '{1}'. If something else publishes it, it is no tevent of that taggregate: root it in a tevent hierarchy of its own, and have a subscriber that wants both subscribe to both.");

   static readonly DiagnosticDescriptor DoesNotImplementTheTeventInterfaceItIsNestedIn = TeventStructureRule.Warning(
      "CompzeTeventive0002",
      "A tevent interface nested in a taggregate's tevent interface doesn't implement it",
      "'{0}' is nested in '{1}', a tevent interface of a taggregate's, without implementing it. A tevent interface nested in another implements it, directly or through another level, so that a subscriber to '{1}' gets it, and its name, read from the root down, says what it is. Have '{0}' extend '{1}', or a level below it.");

   static readonly DiagnosticDescriptor ExtendsATaggregateItsTaggregateNeitherIsNorInherits = TeventStructureRule.Warning(
      "CompzeTeventive0003",
      "A taggregate's tevent interface extends a tevent interface of a taggregate its taggregate neither is nor inherits",
      "'{0}' extends '{1}', a tevent interface of the taggregate whose tevents '{2}' roots, which is neither the taggregate of '{0}' nor one that taggregate inherits. A taggregate's tevent interface directly extends only tevent interfaces of its own taggregate, or of a taggregate its taggregate inherits; Compze's own interfaces don't count. Otherwise a subscriber to the tevents of '{2}' gets tevents its taggregate never published. If the two taggregates have something in common, declare it in the tevents of each, or make it a shared tomponent of each.");

   const string OneRootPerTaggregate = "A taggregate's tevents don't have exactly one root, which directly extends ITaggregateTevent, ITaggregateTeventWithIdentity or one other taggregate's root";
   const string WhatTheRootExtends = "The root of a taggregate's tevents, and it alone, directly extends either ITaggregateTevent or ITaggregateTeventWithIdentity, or the root of the one taggregate its taggregate inherits, so that every tevent of a taggregate is in one hierarchy, read from that root.";

   static readonly DiagnosticDescriptor ALevelExtendsWhatOnlyARootExtends = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerTaggregate,
      $"'{{0}}' is nested in '{{1}}', a tevent interface of a taggregate's, yet directly extends '{{2}}', as only the root of a taggregate's tevents does. {WhatTheRootExtends} Remove '{{2}}' from what '{{0}}' extends.");

   static readonly DiagnosticDescriptor ARootExtendsAnotherTaggregatesRootAndWhatOnlyARootExtends = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerTaggregate,
      $"'{{0}}' extends '{{1}}', the root of another taggregate's tevents, and directly '{{2}}' too. {WhatTheRootExtends} Remove '{{2}}' from what '{{0}}' extends.");

   static readonly DiagnosticDescriptor ARootExtendsWhatItIsAlready = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerTaggregate,
      $"'{{0}}' directly extends '{{1}}', though it is a '{{1}}' already, through '{{2}}'. {WhatTheRootExtends} Remove '{{1}}' from what '{{0}}' extends.");

   static readonly DiagnosticDescriptor ARootExtendsTheRootsOfTwoTaggregates = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerTaggregate,
      "'{0}' extends '{1}' and '{2}', the roots of the tevents of two taggregates. The root of a taggregate's tevents extends the root of one other taggregate's at most: that of the taggregate its taggregate inherits, as a taggregate inherits one other at most. Every tevent of '{0}' reaches the subscribers of both, though one of those taggregates never published it. Have '{0}' extend the root of the taggregate its taggregate inherits, and no other. Where its taggregate has something to tell the subscribers of the other's tevents, have it publish a tevent of its own, which they subscribe to.");

   static readonly DiagnosticDescriptor ARootExtendsNeitherITaggregateTeventNorAnotherRoot = TeventStructureRule.Warning(
      "CompzeTeventive0009",
      OneRootPerTaggregate,
      $"'{{0}}' is nested in no tevent interface of a taggregate's, so it is the root of a taggregate's tevents, yet it directly extends neither ITaggregateTevent nor ITaggregateTeventWithIdentity nor another taggregate's root. {WhatTheRootExtends} If '{{0}}' roots a taggregate's tevents, have it extend ITaggregateTevent or ITaggregateTeventWithIdentity, or, for a taggregate that inherits another, the other's root. If it is a tevent of a taggregate, nest it in the root of that taggregate's tevents, in the level it is a kind of.");

   const string NoRootWithoutLevels = "The root of a taggregate's tevents has no levels nested in it";

   const string IfItRootsABaseTaggregate = " If '{0}' is the root of a base taggregate, pull up into it the tevents that the taggregates inheriting it share. Suppress this warning only if that base taggregate truly publishes nothing.";

   static readonly DiagnosticDescriptor ARootHasNoLevels = TeventStructureRule.Warning(
      "CompzeTeventive0010",
      NoRootWithoutLevels,
      "'{0}' is the root of a taggregate's tevents, yet no tevent interface is nested in it. Every tevent interface of a taggregate except its root is nested in the root, in the level it extends, so that the root shows in one place everything the taggregate publishes: a root without levels is a hierarchy declared flat. Nest the taggregate's tevents in '{0}'." + IfItRootsABaseTaggregate);

   static readonly DiagnosticDescriptor ARootExtendingAnotherHasNoLevels = TeventStructureRule.Warning(
      "CompzeTeventive0010",
      NoRootWithoutLevels,
      "'{0}' extends '{1}', the root of a taggregate's tevents, from outside it, and no tevent interface is nested in it. Only the root of the own tevents of a taggregate that inherits another extends the other's root, and those tevents are nested in it. If the taggregate whose tevents '{1}' roots publishes '{0}', nest '{0}' in '{1}'. If '{0}' roots the own tevents of a taggregate that inherits that one, nest those tevents in '{0}': a taggregate that publishes no tevents of its own needs no root of its own. If something else publishes '{0}', root it in a tevent hierarchy of its own." + IfItRootsABaseTaggregate);

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
   [
      IsNotNestedInItsRoot, DoesNotImplementTheTeventInterfaceItIsNestedIn, ExtendsATaggregateItsTaggregateNeitherIsNorInherits,
      ALevelExtendsWhatOnlyARootExtends, ARootExtendsAnotherTaggregatesRootAndWhatOnlyARootExtends, ARootExtendsWhatItIsAlready,
      ARootExtendsTheRootsOfTwoTaggregates, ARootExtendsNeitherITaggregateTeventNorAnotherRoot, ARootHasNoLevels, ARootExtendingAnotherHasNoLevels
   ];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.Of(compilation.Compilation) is not {} tevents) return;
         compilation.RegisterSymbolAction(type => new CheckOfTheInterface(type, tevents).Run(), SymbolKind.NamedType);
         compilation.RegisterSyntaxNodeAction(declaration => new CheckOfTheBases(declaration, tevents).Run(), SyntaxKind.InterfaceDeclaration);
      });
   }

   /// <summary>The checks of an interface reported at its name: what it is nested in, what it is nested within it, and, for a root, whether it extends one at all.</summary>
   sealed class CheckOfTheInterface
   {
      readonly SymbolAnalysisContext _context;
      readonly TaggregateTevents _tevents;
      readonly INamedTypeSymbol _interface;

      internal CheckOfTheInterface(SymbolAnalysisContext context, TaggregateTevents tevents)
      {
         _context = context;
         _tevents = tevents;
         _interface = (INamedTypeSymbol)context.Symbol;
      }

      internal void Run()
      {
         if(_interface.TypeKind != TypeKind.Interface) return;

         if(TheTaggregatesTeventInterfaceItIsNestedIn is {} container)
         {
            if(_tevents.IsAnyTeventInterface(_interface) && !TaggregateTevents.Extends(_interface, container))
               Report(DoesNotImplementTheTeventInterfaceItIsNestedIn, _interface, container);
         }
         else if(_tevents.IsARoot(_interface) && !ExtendsALevel) CheckAsARoot();
      }

      void CheckAsARoot()
      {
         var rootsItExtends = _interface.Interfaces.Where(_tevents.IsATeventInterface).ToList();
         if(rootsItExtends.Count == 0 && !_interface.Interfaces.Any(_tevents.IsWhatOnlyARootDirectlyExtends))
            Report(ARootExtendsNeitherITaggregateTeventNorAnotherRoot, _interface);

         if(!HasATeventInterfaceNestedIn(_interface))
         {
            if(rootsItExtends.Count > 0) Report(ARootExtendingAnotherHasNoLevels, _interface, rootsItExtends[0]);
            else Report(ARootHasNoLevels, _interface);
         }
      }

      INamedTypeSymbol? TheTaggregatesTeventInterfaceItIsNestedIn =>
         _tevents.IsATeventInterface(_interface.ContainingType) ? _interface.ContainingType : null;

      /// <summary>Whether it extends a level, as no root does: that is warned of at the level it extends, as a tevent declared outside its root.</summary>
      bool ExtendsALevel => _interface.Interfaces.Any(it => _tevents.IsATeventInterface(it) && _tevents.IsWithinATaggregatesTevents(it));

      bool HasATeventInterfaceNestedIn(INamedTypeSymbol type) =>
         type.GetTypeMembers().Any(it => _tevents.IsAnyTeventInterface(it) || HasATeventInterfaceNestedIn(it));

      void Report(DiagnosticDescriptor rule, params ISymbol[] symbols) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, _interface.Locations[0], symbols.Select(Display.Of).ToArray<object>()));
   }

   /// <summary>The checks of the bases one declaration of an interface lists, each reported at the base it concerns.</summary>
   sealed class CheckOfTheBases
   {
      readonly SyntaxNodeAnalysisContext _context;
      readonly TaggregateTevents _tevents;
      readonly InterfaceDeclarationSyntax _declaration;
      readonly INamedTypeSymbol? _interface;

      internal CheckOfTheBases(SyntaxNodeAnalysisContext context, TaggregateTevents tevents)
      {
         _context = context;
         _tevents = tevents;
         _declaration = (InterfaceDeclarationSyntax)context.Node;
         _interface = context.SemanticModel.GetDeclaredSymbol(_declaration, context.CancellationToken);
      }

      internal void Run()
      {
         if(_interface is null || !_tevents.IsATeventInterface(_interface)) return;

         if(_tevents.TheTeventInterfaceItIsWithin(_interface) is {} container)
         {
            if(IsALevelOf(container)) CheckAsALevelOf(container);
         }
         else CheckAsARoot();
      }

      /// <summary>
      /// Whether the interface is a level within <paramref name="container"/>: one nested in it that doesn't implement it is warned of<br/>
      /// at its name, and its bases tell nothing more.
      /// </summary>
      bool IsALevelOf(INamedTypeSymbol container) =>
         !SymbolEqualityComparer.Default.Equals(_interface!.ContainingType, container) || TaggregateTevents.Extends(_interface!, container);

      void CheckAsALevelOf(INamedTypeSymbol container)
      {
         var rootsOfItsTaggregate = _tevents.RootsOf(container);
         foreach(var (syntax, @base) in TheBases())
         {
            if(_tevents.IsWhatOnlyARootDirectlyExtends(@base))
               Report(ALevelExtendsWhatOnlyARootExtends, syntax, _interface!, container, @base);
            else if(_tevents.IsATeventInterface(@base)
                 && _tevents.RootsOf(@base).FirstOrDefault(root => !rootsOfItsTaggregate.Contains(root, SymbolEqualityComparer.Default)) is {} rootOfAnotherTaggregate)
               Report(ExtendsATaggregateItsTaggregateNeitherIsNorInherits, syntax, _interface!, @base, rootOfAnotherTaggregate);
         }
      }

      void CheckAsARoot()
      {
         var levels = TheBases().Where(it => _tevents.IsATeventInterface(it.Type) && _tevents.IsWithinATaggregatesTevents(it.Type)).ToList();
         foreach(var (syntax, level) in levels) Report(IsNotNestedInItsRoot, syntax, _interface!, level, TheRootOf(level));
         if(levels.Count > 0) return;

         var roots = _interface!.Interfaces.Where(_tevents.IsATeventInterface).ToList();
         foreach(var (syntax, @base) in TheBases())
         {
            if(_tevents.IsWhatOnlyARootDirectlyExtends(@base))
               CheckWhatOnlyARootExtends(syntax, @base, roots);
            else if(_tevents.IsATeventInterface(@base))
               CheckTheRoot(syntax, @base, roots);
         }
      }

      /// <summary>
      /// Checks <paramref name="compzesInterface"/>, which only a root directly extends: it is redundant beside another taggregate's root,<br/>
      /// and beside the other one of the two.
      /// </summary>
      void CheckWhatOnlyARootExtends(BaseTypeSyntax syntax, INamedTypeSymbol compzesInterface, IReadOnlyList<INamedTypeSymbol> roots)
      {
         if(roots.Count > 0)
            Report(ARootExtendsAnotherTaggregatesRootAndWhatOnlyARootExtends, syntax, _interface!, roots[0], compzesInterface);
         else if(_interface!.Interfaces.FirstOrDefault(other => _tevents.IsWhatOnlyARootDirectlyExtends(other) && TaggregateTevents.Extends(other, compzesInterface)) is {} other)
            Report(ARootExtendsWhatItIsAlready, syntax, _interface!, compzesInterface, other);
      }

      /// <summary>Checks <paramref name="root"/>, another taggregate's root: one other root at most, and none that another one extends.</summary>
      void CheckTheRoot(BaseTypeSyntax syntax, INamedTypeSymbol root, IReadOnlyList<INamedTypeSymbol> roots)
      {
         if(roots.FirstOrDefault(other => TaggregateTevents.Extends(other, root)) is {} rootThatExtendsIt)
            Report(ARootExtendsWhatItIsAlready, syntax, _interface!, root, rootThatExtendsIt);
         else if(roots.TakeWhile(other => !SymbolEqualityComparer.Default.Equals(other, root))
                      .FirstOrDefault(other => !TaggregateTevents.Extends(root, other)) is {} anotherTaggregatesRoot)
            Report(ARootExtendsTheRootsOfTwoTaggregates, syntax, _interface!, anotherTaggregatesRoot, root);
      }

      /// <summary>The types this declaration lists as bases, each with the syntax that names it.</summary>
      IEnumerable<(BaseTypeSyntax Syntax, INamedTypeSymbol Type)> TheBases() =>
         (_declaration.BaseList?.Types ?? default)
        .Select(syntax => (Syntax: syntax, Type: _context.SemanticModel.GetTypeInfo(syntax.Type, _context.CancellationToken).Type as INamedTypeSymbol))
        .Where(it => it.Type is not null)
        .Select(it => (it.Syntax, it.Type!));

      INamedTypeSymbol TheRootOf(INamedTypeSymbol level) => TaggregateTevents.TheMostDerivedOf(_tevents.RootsOf(level)) ?? level;

      void Report(DiagnosticDescriptor rule, BaseTypeSyntax at, params ISymbol[] symbols) =>
         _context.ReportDiagnostic(Diagnostic.Create(rule, at.GetLocation(), symbols.Select(Display.Of).ToArray<object>()));
   }
}
