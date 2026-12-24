using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a taggregate's tevent listed as a serialization sample with the <c>Tessage</c> of Compze.Tessaging.Testing, which knows<br/>
/// nothing of taggregates: the sample is then of a form that no endpoint stores.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventSampleAnalyzer : DiagnosticAnalyzer
{
   //review-naming: CompzeTeventive0018, the next free id.
   static readonly DiagnosticDescriptor TaggregateTeventSampledWithoutTaggregate = TeventStructureRule.Warning(
      "CompzeTeventive0018",
      "A taggregate's tevent is sampled without its taggregate class",
      "A value of '{0}', a taggregate's tevent, is listed here as a serialization sample without its taggregate class. A taggregate gives each tevent it publishes its id, its version and the time, and wraps it in its own wrapper, and an endpoint stores it so. Listed like this, the sample has none of that, and guards nothing that is stored. List it with the taggregate class that publishes it: Tessage<TTaggregate>(tevent), of the package Compze.Teventive.Tessaging.Testing.");

   const string TessageSamplesType = "Compze.Tessaging.Testing.SerializationSamplesTessagingExtensions";

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [TaggregateTeventSampledWithoutTaggregate];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.FromCompilation(compilation.Compilation) is not {} tevents) return;
         if(compilation.Compilation.GetTypeByMetadataName(TessageSamplesType) is not {} samplesType) return;
         compilation.RegisterOperationAction(invocation => CheckSample(invocation, tevents, samplesType), OperationKind.Invocation);
      });
   }

   static void CheckSample(OperationAnalysisContext context, TaggregateTevents tevents, INamedTypeSymbol samplesType)
   {
      var invocation = (IInvocationOperation)context.Operation;
      if(!IsDeclaredIn(invocation.TargetMethod, samplesType)) return;

      //The parameter of the overload that takes a tessage with no wrapper of its publisher's.
      if(invocation.Arguments.FirstOrDefault(it => it.Parameter?.Type.Name == "IAtLeastOnceTessage") is not { Value: var tessage }) return;

      var tessageType = UnwrapImplicitConversions(tessage).Type;
      if(!tevents.IsTaggregateTevent(tessageType)) return;

      context.ReportDiagnostic(Diagnostic.Create(TaggregateTeventSampledWithoutTaggregate, tessage.Syntax.GetLocation(), Display.Format(tessageType!)));
   }

   ///<summary>Whether <paramref name="type"/> declares <paramref name="method"/>, in an extension block, which the compiler models as a type nested in<br/>
   /// it, or directly.</summary>
   static bool IsDeclaredIn(IMethodSymbol method, INamedTypeSymbol type)
   {
      for(var declaringType = method.ContainingType; declaringType is not null; declaringType = declaringType.ContainingType)
      {
         if(SymbolEqualityComparer.Default.Equals(declaringType.OriginalDefinition, type)) return true;
      }
      return false;
   }

   static IOperation UnwrapImplicitConversions(IOperation value)
   {
      while(value is IConversionOperation { IsImplicit: true } conversion) value = conversion.Operand;
      return value;
   }
}
