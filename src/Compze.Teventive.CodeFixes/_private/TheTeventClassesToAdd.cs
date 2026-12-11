using Compze.Teventive.Analyzers;
using Compze.Teventive.Analyzers._internal;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Compze.Teventive.CodeFixes._private;

/// <summary>
/// The tevent classes the code fix adds for a tevent interface that no class implements: its own, and the class of each interface it<br/>
/// is nested in that has none, down from the innermost that has one, the anchor, which the added classes are nested in.
/// </summary>
/// <remarks>
/// Each added class declares exactly one tevent interface, and derives from the class of the interface that one is nested in. The<br/>
/// classes of the interfaces it is nested in are abstract, as they exist so that the ones below derive from them. Where the root has<br/>
/// no class either, the root's class is added too, in a new file beside the file of the root.
/// </remarks>
sealed class TheTeventClassesToAdd
{
   readonly Project _project;
   readonly TeventClassShapes _shapes;

   /// <summary>How the class of the interface the warning is of is named, nested in the classes it is nested in, such as <c>UserTevent.Profile.Renamed</c>.</summary>
   internal string TheClassOfTheInterface { get; }

   TheTeventClassesToAdd(Project project, TeventClassShapes shapes, string theClassOfTheInterface)
   {
      _project = project;
      _shapes = shapes;
      TheClassOfTheInterface = theClassOfTheInterface;
   }

   /// <summary>
   /// The classes to add for the tevent interface <paramref name="diagnostic"/> warns has none, or null where the code fix can't add them,<br/>
   /// such as where its class's name is taken, or the class it is to be nested in has no body of braces to add it to.
   /// </summary>
   internal static async Task<TheTeventClassesToAdd?> ForAsync(Project project, Diagnostic diagnostic, CancellationToken cancellation)
   {
      if(await project.GetCompilationAsync(cancellation).ConfigureAwait(false) is not {} compilation
         || TaggregateTevents.Of(compilation) is not {} tevents
         || TheInterfaceOf(diagnostic, compilation) is not {} teventInterface) return null;

      var classes = new TeventClassesOfTheAssembly(compilation.Assembly);
      if(classes.AnyImplements(teventInterface)) return null;
      return TeventClassShapes.For(teventInterface, tevents, classes, compilation, cancellation) is {} shapes
                ? new TheTeventClassesToAdd(project, shapes, shapes.TheNameOfTheInterfacesClass)
                : null;
   }

   /// <summary>
   /// Adds, to <paramref name="project"/>'s code, the classes of each tevent interface one of <paramref name="diagnostics"/> warns has none,<br/>
   /// one after the other, each to the code as the one before left it.
   /// </summary>
   internal static async Task<Solution> AddToAsync(Project project, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellation)
   {
      var solution = project.Solution;
      foreach(var diagnostic in diagnostics.Where(it => it.Id == TeventClassCoverageAnalyzer.HasNoTeventClassId))
      {
         if(await ForAsync(solution.GetProject(project.Id)!, diagnostic, cancellation).ConfigureAwait(false) is not {} classes) continue;
         solution = await classes.AddedAsync(cancellation).ConfigureAwait(false);
      }
      return solution;
   }

   async Task<Solution> AddedAsync(CancellationToken cancellation)
   {
      if(_shapes.Anchor is {} anchor)
      {
         var document = _project.Solution.GetDocument(anchor.SyntaxTree)!;
         var text = await document.GetTextAsync(cancellation).ConfigureAwait(false);
         return _project.Solution.WithDocumentText(document.Id, text.WithChanges(_shapes.TheInsertionInto(anchor, text)));
      }

      var besideIt = _project.Solution.GetDocument(_shapes.TheRootsDeclaration.SyntaxTree)!;
      return _project.AddDocument(_shapes.TheNewFilesName, SourceText.From(_shapes.TheNewFilesText()), besideIt.Folders, TheNewFilesPath(besideIt)).Project.Solution;
   }

   string? TheNewFilesPath(Document besideIt) =>
      besideIt.FilePath is {} path ? Path.Combine(Path.GetDirectoryName(path)!, _shapes.TheNewFilesName) : null;

   static INamedTypeSymbol? TheInterfaceOf(Diagnostic diagnostic, Compilation compilation) =>
      diagnostic.Properties.TryGetValue(TeventClassCoverageAnalyzer.TheTeventInterfaceProperty, out var declarationId) && declarationId is not null
         ? DocumentationCommentId.GetFirstSymbolForDeclarationId(declarationId, compilation) as INamedTypeSymbol
         : null;
}
