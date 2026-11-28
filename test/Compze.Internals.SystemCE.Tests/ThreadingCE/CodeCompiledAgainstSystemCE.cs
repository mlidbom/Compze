using System.Reflection;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Compze.Internals.SystemCE.Tests.ThreadingCE;

///<summary>Code a consumer of Compze.Internals.SystemCE writes, compiled the way a consuming project compiles it: against the<br/>
/// SystemCE assembly under specification and the .NET libraries this process runs on.</summary>
///<remarks>Some of SystemCE's promises are about what a consumer's code compiles to, or whether it compiles at all, such as an<br/>
/// overload that refuses a call at compile time. A specification of what SystemCE does at run time can't see those; compiling<br/>
/// consumer code here is how a specification observes them.</remarks>
sealed class CodeCompiledAgainstSystemCE
{
   static readonly Lazy<IReadOnlyList<MetadataReference>> References = new(ReferencesToSystemCEAndTheDotNetLibraries);

   readonly IReadOnlyList<Diagnostic> _errors;

   CodeCompiledAgainstSystemCE(IReadOnlyList<Diagnostic> errors) => _errors = errors;

   ///<summary>The errors compiling the code gave, each as the compiler reports it: its location, id and message.</summary>
   public IReadOnlyList<string> Errors => [.._errors.Select(it => it.ToString())];

   ///<summary>Compiles <paramref name="statements"/> as the body of an async method.</summary>
   public static CodeCompiledAgainstSystemCE Compiling(string statements)
   {
      var source = $$"""
                     using System;
                     using System.Threading;
                     using System.Threading.Tasks;
                     using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

                     static class Consumer
                     {
                        static async Task Consuming()
                        {
                           {{statements}}
                        }
                     }
                     """;

      var compilation = CSharpCompilation.Create(assemblyName: "Consumer",
                                                 [CSharpSyntaxTree.ParseText(source, CSharpParseOptions.Default.WithLanguageVersion(LanguageVersion.Latest))],
                                                 References.Value,
                                                 new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

      return new CodeCompiledAgainstSystemCE([..compilation.GetDiagnostics().Where(it => it.Severity == DiagnosticSeverity.Error)]);
   }

   ///<summary>Compze.Internals.SystemCE, the assemblies it references, and the managed assemblies the runtime trusts from its own directory.</summary>
   static IReadOnlyList<MetadataReference> ReferencesToSystemCEAndTheDotNetLibraries()
   {
      var runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
      var dotNetLibraries = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
                                                                                      .Where(path => string.Equals(Path.GetDirectoryName(path), runtimeDirectory, StringComparison.OrdinalIgnoreCase));
      var systemCE = typeof(TaskCE).Assembly;
      var systemCEAndTheAssembliesItReferences = systemCE.GetReferencedAssemblies()
                                                         .Select(Assembly.Load)
                                                         .Append(systemCE)
                                                         .Select(it => it.Location);

      return [..dotNetLibraries.Concat(systemCEAndTheAssembliesItReferences)
                               .Distinct(StringComparer.OrdinalIgnoreCase)
                               .Select(path => MetadataReference.CreateFromFile(path))];
   }
}
