using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Compze.Teventive.Analyzers._private;

/// <summary>Identifiers worth binding: a nested interface's own sname, or a using alias that could stand for it.</summary>
static class PossibleTeventReferenceNames
{
   internal static HashSet<string> GetNames(Compilation compilation, CancellationToken cancellation)
   {
      var names = new HashSet<string>(StringComparer.Ordinal);
      for(var submission = compilation; submission is not null; submission = submission.ScriptCompilationInfo?.PreviousScriptCompilation)
      {
         foreach(var tree in submission.SyntaxTrees)
            AddSourceNames(tree.GetCompilationUnitRoot(cancellation), names);
         foreach(var module in submission.Assembly.Modules.Skip(1))
            AddReferencedNames(module, names, cancellation);
         foreach(var assembly in submission.SourceModule.ReferencedAssemblySymbols)
            foreach(var module in assembly.Modules)
               AddReferencedNames(module, names, cancellation);
      }
      return names;
   }

   static void AddSourceNames(CompilationUnitSyntax root, HashSet<string> names)
   {
      foreach(var declaration in root.DescendantNodes(it => it is CompilationUnitSyntax or BaseNamespaceDeclarationSyntax or TypeDeclarationSyntax))
         switch(declaration)
         {
            case InterfaceDeclarationSyntax { Parent: TypeDeclarationSyntax } nested:
               names.Add(nested.Identifier.ValueText);
               break;
            case UsingDirectiveSyntax { Alias: {} alias }:
               names.Add(alias.Name.Identifier.ValueText);
               break;
         }
   }

   static void AddReferencedNames(IModuleSymbol module, HashSet<string> names, CancellationToken cancellation)
   {
      cancellation.ThrowIfCancellationRequested();
      if(module.GetMetadata() is not {} metadata)
      {
         // A reference to another compilation in an IDE has its type identifiers already indexed by Roslyn.
         names.UnionWith(module.ContainingAssembly.TypeNames);
         return;
      }

      var reader = metadata.GetMetadataReader();
      foreach(var handle in reader.TypeDefinitions)
      {
         var type = reader.GetTypeDefinition(handle);
         if(!type.IsNested || (type.Attributes & TypeAttributes.Interface) == 0) continue;
         var name = reader.GetString(type.Name);
         var arity = name.IndexOf('`');
         names.Add(arity < 0 ? name : name.Substring(0, arity));
      }
   }
}
