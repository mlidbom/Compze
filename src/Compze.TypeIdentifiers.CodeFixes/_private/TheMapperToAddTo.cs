using Compze.TypeIdentifiers.Analyzers;
using Compze.TypeIdentifiers.Analyzers._internal;
using Microsoft.CodeAnalysis;

namespace Compze.TypeIdentifiers.CodeFixes._private;

/// <summary>
/// The type mapper of a project's assembly, as the code fix adds mappings to it: the mapper that says it maps every type of the<br/>
/// assembly that can be a value, read, with its <c>Map</c> method in the project's source.
/// </summary>
sealed class TheMapperToAddTo
{
   readonly Project _project;
   readonly Compilation _compilation;
   readonly TheAssemblysTypeMapper _mapper;
   readonly TheMappersMappings _mappings;

   TheMapperToAddTo(Project project, Compilation compilation, TheAssemblysTypeMapper mapper, TheMappersMappings mappings)
   {
      _project = project;
      _compilation = compilation;
      _mapper = mapper;
      _mappings = mappings;
   }

   /// <summary>
   /// The type mapper of <paramref name="project"/>'s assembly, or null where the code fix can add nothing to it: the assembly declares<br/>
   /// none that maps every type that can be a value, the mapper has a part that can't be read, so that which types it maps is unknown,<br/>
   /// or its <c>Map</c> method is an expression that is no calls on the registrar, which no call can be added to.
   /// </summary>
   internal static async Task<TheMapperToAddTo?> ReadAsync(Project project, CancellationToken cancellation)
   {
      if(await project.GetCompilationAsync(cancellation).ConfigureAwait(false) is not {} compilation) return null;
      if(TheAssemblysTypeMapper.ThatMapsEveryTypeThatCanBeAValueOf(compilation) is not {} mapper) return null;
      var mappings = TheMappersMappings.Of(mapper, tree => compilation.GetSemanticModel(tree), cancellation);
      return mappings is { CanAllBeRead: true, MapMethod: {} mapMethod, Registrar: {} registrar } && MappingInsertion.CanAddTo(mapMethod, registrar.Name)
                ? new TheMapperToAddTo(project, compilation, mapper, mappings)
                : null;
   }

   /// <summary>
   /// Adds a mapping to a new type id to the type mapper of <paramref name="project"/>'s assembly for each type that one of<br/>
   /// <paramref name="diagnostics"/> warns has none, and that the mapper can name and doesn't map yet.
   /// </summary>
   internal static async Task<Solution> AddMappingsToAsync(Project project, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellation)
   {
      if(await ReadAsync(project, cancellation).ConfigureAwait(false) is not {} mapper) return project.Solution;
      var types = mapper.TypesItCanMap(diagnostics);
      return types.Count == 0 ? project.Solution : await mapper.WithMappingsOfAsync(types, cancellation).ConfigureAwait(false);
   }

   /// <summary>
   /// The types <paramref name="diagnostics"/> warn have no type id that the mapper can map: those it doesn't map yet, and can name,<br/>
   /// in the order of their names, each once.
   /// </summary>
   internal IReadOnlyList<INamedTypeSymbol> TypesItCanMap(IEnumerable<Diagnostic> diagnostics) =>
      diagnostics.Where(it => it.Id == TypeIdAnalyzer.HasNoTypeIdId)
                 .Select(it => it.Properties.TryGetValue(TypeIdAnalyzer.TheTypeProperty, out var declarationId) && declarationId is not null
                                  ? DocumentationCommentId.GetFirstSymbolForDeclarationId(declarationId, _compilation) as INamedTypeSymbol
                                  : null)
                 .OfType<INamedTypeSymbol>()
                 .Where(it => !_mappings.Maps(it) && _compilation.IsSymbolAccessibleWithin(it, _mapper.Mapper))
                 .Distinct<INamedTypeSymbol>(SymbolEqualityComparer.Default)
                 .OrderBy(it => it.ToDisplayString(), StringComparer.Ordinal)
                 .ToList();

   /// <summary>The solution with the mapper's <c>Map</c> method mapping each of <paramref name="types"/> to a type id of its own, a new GUID.</summary>
   async Task<Solution> WithMappingsOfAsync(IReadOnlyList<INamedTypeSymbol> types, CancellationToken cancellation)
   {
      var mapMethod = _mappings.MapMethod!;
      if(_project.Solution.GetDocument(mapMethod.SyntaxTree) is not {} document) return _project.Solution;
      var text = await document.GetTextAsync(cancellation).ConfigureAwait(false);
      var semanticModel = _compilation.GetSemanticModel(mapMethod.SyntaxTree);
      var position = mapMethod.ParameterList.Span.End;
      var calls = types.Select(type => MappingCall.Of(type, Guid.NewGuid().ToString("D"), it => it.ToMinimalDisplayString(semanticModel, position))).ToList();
      return _project.Solution.WithDocumentText(document.Id, text.WithChanges(MappingInsertion.Of(calls, mapMethod, _mappings.Registrar!.Name, text)));
   }
}
