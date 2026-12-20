using System.Collections.Immutable;
using Compze.Teventive.Analyzers._internal;
using Compze.Teventive.Analyzers._private;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Compze.Teventive.Analyzers;

/// <summary>
/// Warns of a taggregate's tevent published through Tessaging's tevent publishers, <c>IUnitOfWorkTeventPublisher</c> and<br/>
/// <c>IIndependentTeventPublisher</c>, or returned for publication in a <c>TommandHandlerResult</c>: only the taggregate publishes its tevents, with its own <c>Publish</c>.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TeventPublishingAnalyzer : DiagnosticAnalyzer
{
   static readonly DiagnosticDescriptor ExternalTaggregateTeventPublication = TeventStructureRule.Warning(
      "CompzeTeventive0007",
      "A taggregate's tevent is published from outside the taggregate",
      "A value of '{0}', a taggregate's tevent, is published here through '{1}', outside the taggregate. Only the taggregate publishes its tevents, with its own Publish: that sets the taggregate's id, its version and the time on the tevent, applies the tevent to the taggregate, and has the taggregate store persist it. Published from anywhere else, it would change no taggregate, and notify every subscriber of something that never happened to one, so '{1}' rejects it with an ArgumentException. Have the taggregate publish it: get the taggregate for update in a unit of work, and call its method that publishes the tevent. If what happened is no change to that taggregate, it is a tevent of whatever publishes it: root it in a tevent hierarchy of its own.");

   /// <summary>The metadata names of Tessaging's interfaces whose methods publish tevents.</summary>
   static readonly ImmutableArray<string> TeventPublisherTypes = ["Compze.Tessaging.TessageBus.IUnitOfWorkTeventPublisher", "Compze.Tessaging.TessageBus.IIndependentTeventPublisher"];

   /// <inheritdoc/>
   public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [ExternalTaggregateTeventPublication];

   /// <inheritdoc/>
   public override void Initialize(AnalysisContext context)
   {
      context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
      context.EnableConcurrentExecution();
      context.RegisterCompilationStartAction(compilation =>
      {
         if(TaggregateTevents.FromCompilation(compilation.Compilation) is not {} tevents) return;
         var publishers = TeventPublisherTypes.Select(compilation.Compilation.GetTypeByMetadataName)
                         .OfType<INamedTypeSymbol>()
                         .ToImmutableArray();
         compilation.RegisterOperationAction(invocation => CheckPublisher(invocation, tevents, publishers), OperationKind.Invocation);
         if(compilation.Compilation.GetTypeByMetadataName("Compze.Tessaging.TessageBus.AtLeastOnce.TommandHandlerResult") is {} resultType)
            compilation.RegisterOperationAction(creation => CheckTommandHandlerResult(creation, tevents, resultType), OperationKind.ObjectCreation);
      });
   }

   static void CheckPublisher(OperationAnalysisContext context, TaggregateTevents tevents, ImmutableArray<INamedTypeSymbol> publishers)
   {
      var invocation = (IInvocationOperation)context.Operation;
      var publisher = invocation.TargetMethod.ContainingType;
      if(!publishers.Contains(publisher.OriginalDefinition, SymbolEqualityComparer.Default)) return;
      if(invocation.Arguments.FirstOrDefault(it => it.Parameter?.Ordinal == 0) is not { Value: var published }) return;

      ReportIfTaggregateTevent(context, tevents, published, publisher);
   }

   static void CheckTommandHandlerResult(OperationAnalysisContext context, TaggregateTevents tevents, INamedTypeSymbol resultType)
   {
      var creation = (IObjectCreationOperation)context.Operation;
      if(!SymbolEqualityComparer.Default.Equals(creation.Type, resultType)) return;
      foreach(var argument in creation.Arguments)
      {
         var items = UnwrapImplicitConversions(argument.Value) switch
         {
            IArrayCreationOperation { Initializer: {} initializer } => initializer.ElementValues,
            ICollectionExpressionOperation collection => collection.Elements,
            _ => ImmutableArray<IOperation>.Empty
         };
         foreach(var item in items) ReportIfTaggregateTevent(context, tevents, item, resultType);
      }
   }

   static void ReportIfTaggregateTevent(OperationAnalysisContext context, TaggregateTevents tevents, IOperation published, INamedTypeSymbol publisher)
   {
      var publishedType = UnwrapImplicitConversions(published).Type;
      if(!tevents.IsTaggregateTevent(publishedType)) return;

      context.ReportDiagnostic(Diagnostic.Create(ExternalTaggregateTeventPublication, published.Syntax.GetLocation(), Display.Format(publishedType!), Display.Format(publisher)));
   }

   static IOperation UnwrapImplicitConversions(IOperation value)
   {
      while(value is IConversionOperation { IsImplicit: true } conversion) value = conversion.Operand;
      return value;
   }
}
