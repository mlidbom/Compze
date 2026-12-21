using System.Collections.Concurrent;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;

///<summary>The endpoint of one running editor. All editors handle the same types. It records what it handles.</summary>
abstract class EditorEndpointDeclaration<TIdentity> : BestEffortEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
{
   readonly ConcurrentQueue<string> _handled = new();

   internal static EditorResource Resource => new(TIdentity.Id, TIdentity.Name);

   ///<summary>What the endpoint has handled, in order, such as <c>open Notes.md</c>.</summary>
   internal IReadOnlyList<string> Handled => [.._handled];

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
      .ForTuery((GetDocumentTuery tuery, EndpointId endpoint) => HandleReturningDocument("get", endpoint, tuery.Path));

   protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((OpenDocumentTommand tommand, EndpointId endpoint) => HandleReturningDocument("open", endpoint, tommand.Path))
      .ForTommand((CloseDocumentTommand tommand) => Record("close", tommand.Path));

   protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((PrintDocumentTommand tommand) =>
       {
          Record("print", tommand.Path);
          return new PrintedDocumentResource(TIdentity.Name, tommand.Path);
       })
      .ForTommand((ShowDocumentTommand tommand) => Record("show", tommand.Path));

   DocumentResource HandleReturningDocument(string action, EndpointId endpoint, string path)
   {
      Record(action, path);
      return new DocumentResource(endpoint, TIdentity.Name, path);
   }

   void Record(string action, string path) => _handled.Enqueue($"{action} {path}");
}

sealed class FirstEditor : EditorEndpointDeclaration<FirstEditor>, IEndpointIdentity
{
   public static string Name => "FirstEditor";
   public static EndpointId Id { get; } = new(Guid.Parse("4b1f0c62-7d3e-4a95-8c28-e06d5f9b1a73"));
}

sealed class SecondEditor : EditorEndpointDeclaration<SecondEditor>, IEndpointIdentity
{
   public static string Name => "SecondEditor";
   public static EndpointId Id { get; } = new(Guid.Parse("c95e2a81-36f4-4d07-b1ea-572d8034cf6b"));
}

///<summary>Knows the editors, and handles none of the types they do.</summary>
class EditorDirectoryEndpointDeclaration : BestEffortEndpointDeclaration<EditorDirectoryEndpointDeclaration>, IEndpointIdentity
{
   public static string Name => "EditorDirectory";
   public static EndpointId Id { get; } = new(Guid.Parse("e7203bd4-91c6-4f58-a3d2-08b64fe715ca"));

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
      .ForTuery((ListRunningEditorsTuery _) => new RunningEditorsResource([FirstEditor.Resource, SecondEditor.Resource]));
}
