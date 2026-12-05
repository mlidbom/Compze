using System.Reflection;
using Compze.Must;
using Compze.Threading.Interprocess.ResourceAccess;
using Compze.Threading.ResourceAccess;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Compze.Threading.Specifications;

public class When_a_consumer_shares_a_value_type
{
   static readonly CSharpCompilation Consumer = CSharpCompilation.Create("Consumer",
      references: new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(IThreadShared).Assembly, typeof(IProcessShared).Assembly }
                 .Select(assembly => MetadataReference.CreateFromFile(assembly.Location)),
      options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

   [Theory]
   [InlineData("typeof(IShared<int>)")]
   [InlineData("typeof(IThreadShared<int>)")]
   [InlineData("typeof(IAwaitableShared<int>)")]
   [InlineData("typeof(IAwaitableThreadShared<int>)")]
   [InlineData("typeof(IProcessShared<int>)")]
   [InlineData("typeof(IAwaitableProcessShared<int>)")]
   [InlineData("typeof(IInterprocessObject<int>)")]
   [InlineData("""IInterprocessObject.NewLocal<int>("counter", null!, () => 0, 4096, new DirectoryInfo("."))""")]
   [InlineData("""IInterprocessObject.NewGlobal<int>("counter", null!, () => 0, 4096, new DirectoryInfo("."))""")]
   [InlineData("IThreadShared.New(0)")]
   [InlineData("IThreadShared.New(0, IMonitor.New())")]
   [InlineData("IAwaitableThreadShared.New(0)")]
   [InlineData("IAwaitableThreadShared.New(0, IAwaitableMonitor.New())")]
   [InlineData("""IProcessShared.Global("counter", 0)""")]
   [InlineData("""IProcessShared.Local("counter", 0)""")]
   [InlineData("""IAwaitableProcessShared.Global("counter", new DirectoryInfo("."), 0)""")]
   [InlineData("""IAwaitableProcessShared.Local("counter", new DirectoryInfo("."), 0)""")]
   public void the_compiler_requires_a_reference_type(string expression)
   {
      var source = $$"""
                     using System.IO;
                     using Compze.Threading;
                     using Compze.Threading.Interprocess.ResourceAccess;
                     using Compze.Threading.ResourceAccess;

                     static class ConsumerCode
                     {
                        static void Share() => _ = {{expression}};
                     }
                     """;
      var cancellationToken = TestContext.Current.CancellationToken;
      var compilation = Consumer.AddSyntaxTrees(CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken));
      var errors = compilation.GetDiagnostics(cancellationToken).Where(it => it.Severity == DiagnosticSeverity.Error);
      errors.Select(it => it.Id).Must().SequenceEqual(["CS0452"]);
   }
}
