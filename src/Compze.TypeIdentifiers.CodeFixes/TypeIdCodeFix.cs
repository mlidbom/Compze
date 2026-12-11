using System.Collections.Immutable;
using Compze.TypeIdentifiers.Analyzers;
using Compze.TypeIdentifiers.Analyzers._internal;
using Compze.TypeIdentifiers.CodeFixes._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;

namespace Compze.TypeIdentifiers.CodeFixes;

/// <summary>
/// Fixes Compze.TypeIdentifiers' warning of a type that can be a value and has no type id: maps the type to a new GUID in its<br/>
/// assembly's type mapper, adding <c>.Map&lt;TheType&gt;("…")</c>, or, for a generic type, <c>.MapOpenGeneric(typeof(TheType&lt;&gt;), "…")</c>,<br/>
/// to the mapper's <c>Map</c> method. Fixing every such warning at once maps every such type.
/// </summary>
/// <remarks>
/// It only adds: every character of the mapper is still there afterwards, in the same order, so no existing mapping is removed or<br/>
/// changed. Where the mappings span lines, it adds whole lines, so every existing line is as it was. Each GUID is made when the fix<br/>
/// is applied, and is from then on code like any other.
/// </remarks>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(TypeIdCodeFix))]
public sealed class TypeIdCodeFix : CodeFixProvider
{
   /// <inheritdoc/>
   public override ImmutableArray<string> FixableDiagnosticIds { get; } = [TypeIdAnalyzer.HasNoTypeIdId];

   /// <inheritdoc/>
   public override FixAllProvider GetFixAllProvider() => new TypeIdsForEveryTypeWithout();

   /// <inheritdoc/>
   public override async Task RegisterCodeFixesAsync(CodeFixContext context)
   {
      foreach(var diagnostic in context.Diagnostics)
      {
         var mapper = await TheMapperToAddTo.ReadAsync(context.Document.Project, context.CancellationToken).ConfigureAwait(false);
         var types = mapper?.TypesItCanMap([diagnostic]) ?? [];
         if(types.Count != 1) continue;
         context.RegisterCodeFix(CodeAction.Create($"Map '{Display.Of(types[0])}' to a new type id",
                                                   cancellation => TheMapperToAddTo.AddMappingsToAsync(context.Document.Project, [diagnostic], cancellation),
                                                   equivalenceKey: TypeIdAnalyzer.HasNoTypeIdId),
                                 diagnostic);
      }
   }
}
