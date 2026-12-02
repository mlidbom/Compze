using System.Reflection;
using Compze.Must;
using Compze.Tessaging.TessageTypes;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Compze.Tessaging.Specifications.Validation;

public class When_a_consumer_declares_a_typermedia_result
{
   static readonly CSharpCompilation Consumer = CSharpCompilation.Create("Consumer",
      references: new[] { typeof(object).Assembly, Assembly.Load("System.Runtime"), typeof(ITypermediaTessage).Assembly }
                 .Select(assembly => MetadataReference.CreateFromFile(assembly.Location)),
      options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

   [Theory]
   [InlineData("ITypermediaTessage<int>")]
   [InlineData("Remotable.NonTransactional.Tueries.Tuery<int>")]
   [InlineData("Remotable.AtMostOnce.AtMostOnceTypermediaTommand<int>")]
   [InlineData("StrictlyLocal.Tommands.StrictlyLocalTommand<int>")]
   public void a_value_type_result_is_a_compiler_error(string contract) =>
      Compile(contract).Must().SequenceEqual([(DiagnosticSeverity.Error, "CS0452")]);

   [Theory]
   [InlineData("ITypermediaTessage<string?>")]
   [InlineData("Remotable.NonTransactional.Tueries.Tuery<string?>")]
   [InlineData("Remotable.AtMostOnce.AtMostOnceTypermediaTommand<string?>")]
   public void a_nullable_reference_result_is_a_compiler_warning(string contract) =>
      Compile(contract).Must().SequenceEqual([(DiagnosticSeverity.Warning, "CS8634")]);

   [Theory]
   [InlineData("Remotable.NonTransactional.Tueries.Tuery<string>")]
   [InlineData("Remotable.AtMostOnce.AtMostOnceTypermediaTommand<string>")]
   public void a_non_nullable_reference_result_compiles_without_warnings(string contract) =>
      Compile(contract).Must().BeEmpty();

   static (DiagnosticSeverity Severity, string Id)[] Compile(string contract)
   {
      var cancellationToken = TestContext.Current.CancellationToken;
      var source = $"using Compze.Tessaging.TessageTypes; abstract class ConsumerTessage : {contract} {{ }}";
      return Consumer.AddSyntaxTrees(CSharpSyntaxTree.ParseText(source, cancellationToken: cancellationToken))
                     .GetDiagnostics(cancellationToken)
                     .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
                     .Select(diagnostic => (diagnostic.Severity, diagnostic.Id)).ToArray();
   }
}
