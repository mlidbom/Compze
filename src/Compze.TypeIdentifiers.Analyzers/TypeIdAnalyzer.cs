using System.Collections.Immutable;
using Compze.TypeIdentifiers.Analyzers._internal;
using Compze.TypeIdentifiers.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.TypeIdentifiers.Analyzers;

/// <summary>
/// Warns of each type that can be a value and has no type id, in an assembly whose type mapper says it maps every such type, with<br/>
/// <c>[assembly: AssemblyTypeMapper(typeof(TheMapper), MapsEveryTypeThatCanBeAValue = true)]</c>; and of each part of that mapper<br/>
/// that it can't read, which leaves which types the mapper maps unknown.
/// </summary>
/// <remarks>
/// Compze writes a value with the type id of its type wherever the type it is declared as isn't the type it is, such as an item of<br/>
/// a list held as an <c>IReadOnlyList&lt;T&gt;</c>. A type with no type id fails only there, when such a value is first written: this<br/>
/// warns of it as the type is written. Compze.TypeIdentifiers.CodeFixes' code fix maps it to a new GUID.
/// </remarks>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TypeIdAnalyzer : DiagnosticAnalyzer
{
   //review-naming: CompzeTypeIdentifiers0001 and CompzeTypeIdentifiers0002, new: the ids of the warnings, which a consumer sees in the
   //   build's log, in the IDE, and in a #pragma or an .editorconfig line that turns one off. After CompzeTeventive0001's pattern.
   /// <summary>The id of the warning of a type that can be a value and has no type id, which the code fix fixes.</summary>
   internal const string HasNoTypeIdId = "CompzeTypeIdentifiers0001";

   /// <summary>The property of a warning of <see cref="HasNoTypeIdId"/> that names the type, by its documentation comment id.</summary>
   internal const string TheTypeProperty = "TheType";

   const string Category = "Design";
   const string ThePageOnTypeIds = "https://compze.net/Compze/TypeIdentifiers/_docs/type-ids.html";

   static readonly DiagnosticDescriptor HasNoTypeId = Warning(
      HasNoTypeIdId,
      "A type that can be a value has no type id",
      "'{0}' can be a value, and '{1}', its assembly's type mapper, says it maps every type of the assembly that can be a value, but gives '{0}' no type id. Compze writes a value with the type id of its type wherever the type it is declared as isn't the type it is, such as a value held behind an interface, or an item of a list held as an IReadOnlyList<T>: a value of '{0}' fails there, when it is first written. {2}");

   static readonly DiagnosticDescriptor CantTellWhatTheMapperMaps = Warning(
      "CompzeTypeIdentifiers0002",
      "This analyzer can't tell which types the type mapper maps",
      "'{0}' says it maps every type of its assembly that can be a value, but this analyzer can't tell which types it maps: {1}. So it warns of no type that has no type id. It reads the mapper's Map method's calls on its registrar, such as map.Map<TheType>(\"…\") and map.MapOpenGeneric(typeof(TheType<>), \"…\"), one after the other or as statements of their own: write the mappings so.");

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [HasNoTypeId, CantTellWhatTheMapperMaps];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(start =>
      {
         if(TheAssemblysTypeMapper.ThatMapsEveryTypeThatCanBeAValueOf(start.Compilation) is not {} mapper) return;
         var compilation = start.Compilation;
         var cancellation = start.CancellationToken;
#pragma warning disable RS1030 // Each type's warning depends on the mapper's Map method, in another file, which no action on the type gives the semantic model of: one model of that one file, made once for the compilation.
         var mappings = new Lazy<TheMappersMappings>(() => TheMappersMappings.Of(mapper, tree => compilation.GetSemanticModel(tree), cancellation));
#pragma warning restore RS1030
         var typesThatCanBeAValue = new TypesThatCanBeAValue(compilation, mapper.Types.AssemblyTypeMapper);
         start.RegisterSymbolAction(type => new CheckOfTheType(type, mapper, mappings.Value, typesThatCanBeAValue).Run(), SymbolKind.NamedType);
         start.RegisterSyntaxTreeAction(file => ReportWhatCantBeReadIn(file, mapper, mappings.Value));
      });
   }

   /// <summary>
   /// Reports each part of the mapper that can't be read in <paramref name="context"/>'s file: in the mapper's <c>Map</c> method, or, where<br/>
   /// that can't be read at all, the attribute that declares the mapper.
   /// </summary>
   static void ReportWhatCantBeReadIn(SyntaxTreeAnalysisContext context, TheAssemblysTypeMapper mapper, TheMappersMappings mappings)
   {
      foreach(var unreadable in mappings.WhatCantBeRead.Where(it => it.Location.SourceTree == context.Tree))
         context.ReportDiagnostic(Diagnostic.Create(CantTellWhatTheMapperMaps, unreadable.Location, Display.Of(mapper.Mapper), unreadable.Why));
   }

   /// <summary>The check of one type of the assembly: that it has a type id, where it can be a value.</summary>
   sealed class CheckOfTheType
   {
      readonly SymbolAnalysisContext _context;
      readonly TheAssemblysTypeMapper _mapper;
      readonly TheMappersMappings _mappings;
      readonly TypesThatCanBeAValue _typesThatCanBeAValue;
      readonly INamedTypeSymbol _type;

      internal CheckOfTheType(SymbolAnalysisContext context, TheAssemblysTypeMapper mapper, TheMappersMappings mappings, TypesThatCanBeAValue typesThatCanBeAValue)
      {
         _context = context;
         _mapper = mapper;
         _mappings = mappings;
         _typesThatCanBeAValue = typesThatCanBeAValue;
         _type = (INamedTypeSymbol)context.Symbol;
      }

      internal void Run()
      {
         if(_mappings.CanAllBeRead && _typesThatCanBeAValue.Include(_type) && !_mappings.Maps(_type)) ReportItHasNoTypeId();
      }

      void ReportItHasNoTypeId()
      {
         var properties = ImmutableDictionary<string, string?>.Empty.Add(TheTypeProperty, DocumentationCommentId.CreateDeclarationId(_type));
         _context.ReportDiagnostic(Diagnostic.Create(HasNoTypeId, _type.Locations[0], properties, Display.Of(_type), Display.Of(_mapper.Mapper), WhatToDo()));
      }

      string WhatToDo()
      {
         var mapping = $"map{MappingCall.Of(_type, "<a new GUID>", Display.Of)}";
         return _context.Compilation.IsSymbolAccessibleWithin(_type, _mapper.Mapper)
                   ? $"Map it in '{Display.Of(_mapper.Mapper)}': {mapping}. The code fix does, with a new GUID."
                   : $"'{Display.Of(_mapper.Mapper)}' can't name it: make it accessible there, and map it: {mapping}.";
      }
   }

   static DiagnosticDescriptor Warning(string id, string title, string message) =>
      new(id, title, message, Category, DiagnosticSeverity.Warning, isEnabledByDefault: true, helpLinkUri: $"{ThePageOnTypeIds}#{id}");
}
