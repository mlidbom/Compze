using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Compze.Tests.Infrastructure.ConsumerProjects;

/// <summary>
/// An assembly that a package puts among its analyzers, for its consumers' compilers and IDEs to load: an assembly of analyzers, or<br/>
/// of code fixes. Loaded into this process as a compiler and an IDE load one into theirs.
/// </summary>
public sealed class AnalyzerAssembly
{
   readonly string _path;

   /// <summary>The assembly at <paramref name="path"/>.</summary>
   public AnalyzerAssembly(string path) => _path = path;

   /// <summary>
   /// The assembly <paramref name="fileName"/>, such as <c>Compze.Teventive.Analyzers.dll</c>, beside the specifications, where their<br/>
   /// build copies it.
   /// </summary>
   public static AnalyzerAssembly FromTestOutput(string fileName) => new(Path.Combine(AppContext.BaseDirectory, fileName));

   /// <summary>Its analyzers of C#, loaded as a compiler loads them.</summary>
   public IReadOnlyList<DiagnosticAnalyzer> LoadAnalyzers() =>
      new AnalyzerFileReference(_path, new InProcessAnalyzerAssemblyLoader()).GetAnalyzers(LanguageNames.CSharp);

   /// <summary>The code fixes it exports, as an IDE finds them.</summary>
   internal IReadOnlyList<CodeFixProvider> LoadCodeFixes() =>
      [..Assembly.LoadFrom(_path).GetTypes()
                 .Where(it => it.GetCustomAttribute<ExportCodeFixProviderAttribute>() is not null)
                 .Select(it => (CodeFixProvider)Activator.CreateInstance(it)!)];

   /// <summary>Loads an analyzer's assembly into this process, as a compiler host loads one into its own.</summary>
   sealed class InProcessAnalyzerAssemblyLoader : IAnalyzerAssemblyLoader
   {
      public void AddDependencyLocation(string fullPath) {}
      public Assembly LoadFromPath(string fullPath) => Assembly.LoadFrom(fullPath);
   }
}
