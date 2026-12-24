// ReSharper disable All

#region usings
using System.Collections.Concurrent;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers.DependencyInjection;
#endregion

#pragma warning disable // Documentation example code: deliberately illustrative, not production code.

namespace Compze.Tessaging.Typermedia.Documentation.EndpointAddressedTessages;

#region tessages
public class OpenDocumentTommand(EndpointId endpoint, string path) : Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand<DocumentResource>(endpoint)
{
   public string Path { get; } = path;
}

public class SaveDocumentTommand(EndpointId endpoint, string path) : Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand(endpoint)
{
   public string Path { get; } = path;
}
#endregion

#region resources
//One running editor, with a form that only that editor's endpoint executes.
public class EditorResource(EndpointId endpoint, string project)
{
   public EndpointId Endpoint { get; } = endpoint;
   public string Project { get; } = project;

   public OpenDocumentTommand OpenDocument(string path) => new(Endpoint, path);
}

public class DocumentResource(EndpointId endpoint, string path)
{
   public EndpointId Endpoint { get; } = endpoint;
   public string Path { get; } = path;

   public SaveDocumentTommand Save() => new(Endpoint, Path);
}
#endregion

#region editor_endpoint
//Each running editor hosts this endpoint, in a process of its own.
class EditorEndpoint : BestEffortEndpointDeclaration<EditorEndpoint>, IEndpointIdentity
{
   public static string Name => "Editor";
   public static EndpointId Id { get; } = EndpointId.New(); //Generated once in each process, so every running editor has its own.

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<OpenDocumentTommand>()
      .Register(Singleton.For<OpenDocuments>().CreatedBy(() => new OpenDocuments()));

   //The endpoint's own id is a dependency like any other: the handler passes it to the resource it returns.
   protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((OpenDocumentTommand tommand, OpenDocuments documents, EndpointId endpoint) =>
       {
          documents.Open(tommand.Path);
          return new DocumentResource(endpoint, tommand.Path);
       })
      .ForTommand((SaveDocumentTommand tommand, OpenDocuments documents) => documents.Save(tommand.Path));
}
#endregion

#region directory_api
public static class EditorsApi
{
   public static Remotable.NonTransactional.Tueries.NewableResultLink<EditorsStartResource> Start => new();
}

public class EditorsStartResource
{
   public ListRunningEditorsTuery RunningEditors => new();

   //An editor posts this when it has started.
   public AddRunningEditorTommand AddRunningEditor(EndpointId endpoint, string project) => new(new EditorResource(endpoint, project));
}

public class ListRunningEditorsTuery : Remotable.NonTransactional.Tueries.Tuery<RunningEditorsResource>;

public class RunningEditorsResource(IReadOnlyList<EditorResource> editors)
{
   public IReadOnlyList<EditorResource> Editors { get; } = editors;

   public EditorResource EditorOf(string project) => Editors.Single(it => it.Project == project);
}

public class AddRunningEditorTommand(EditorResource editor) : Remotable.NonTransactional.Tommands.TypermediaTommand
{
   public EditorResource Editor { get; } = editor;
}
#endregion

#region directory_endpoint
//The one endpoint that knows which editors run.
class EditorDirectoryEndpoint : BestEffortEndpointDeclaration<EditorDirectoryEndpoint>, IEndpointIdentity
{
   public static string Name => "EditorDirectory";
   public static EndpointId Id { get; } = new(Guid.Parse("5D0E83B7-62F1-4C9A-8E24-A7B1960DC35F"));

   readonly ConcurrentDictionary<string, EditorResource> _runningEditors = new();

   protected override void RegisterComponents(IComponentRegistrar registrar) => registrar
      .RequireMappedTypesFromAssemblyContaining<ListRunningEditorsTuery>();

   protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
      .ForTuery((ListRunningEditorsTuery _) => new RunningEditorsResource([.._runningEditors.Values]));

   protected override void RegisterNonTransactionalTypermediaTommandHandlers(INonTransactionalTypermediaTommandHandlerRegistrar handle) => handle
      .ForTommand((AddRunningEditorTommand tommand) => { _runningEditors[tommand.Editor.Project] = tommand.Editor; });
}
#endregion

class OpenDocuments
{
   public void Open(string path) => Console.WriteLine($"Opened {path}");
   public void Save(string path) => Console.WriteLine($"Saved {path}");
}

static class NavigatingTheEditorsExample
{
   internal static async Task RunAsync(IRemotableTypermediaNavigator navigator)
   {
      #region navigating
      await navigator.NavigateAsync(NavigationSpecification.Get(EditorsApi.Start)
                                                           .Get(start => start.RunningEditors)
                                                           .Post(running => running.EditorOf("Analytical Engine").OpenDocument("Notes.md"))
                                                           .Post(document => document.Save()));
      #endregion
   }

   internal static async Task AddRunningEditorAsync(IRemotableTypermediaNavigator navigator)
   {
      #region adding_editor
      await navigator.PostAsync(new EditorsStartResource().AddRunningEditor(EditorEndpoint.Id, "Analytical Engine"));
      #endregion
   }
}
