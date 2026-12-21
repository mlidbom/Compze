using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageTypes;

// ReSharper disable MemberCanBeInternal serialization...

namespace Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;

///<summary>Gets the running editors from the one endpoint that knows them.</summary>
public class ListRunningEditorsTuery : Remotable.NonTransactional.Tueries.Tuery<RunningEditorsResource>;

public class RunningEditorsResource(IReadOnlyList<EditorResource> editors)
{
   public IReadOnlyList<EditorResource> Editors { get; } = editors;

   public EditorResource Editor(string name) => Editors.Single(it => it.Name == name);
}

///<summary>One running editor. Every editor's endpoint serves the same tueries and tommands, so those this resource creates are<br/>
/// addressed to its own.</summary>
public class EditorResource(EndpointId endpoint, string name)
{
   public EndpointId Endpoint { get; } = endpoint;
   public string Name { get; } = name;

   public GetDocumentTuery Document(string path) => new(Endpoint, path);
   public OpenDocumentTommand OpenDocument(string path) => new(Endpoint, path);
}

public class DocumentResource(EndpointId endpoint, string editor, string path)
{
   public EndpointId Endpoint { get; } = endpoint;
   public string Editor { get; } = editor;
   public string Path { get; } = path;

   public CloseDocumentTommand Close() => new(Endpoint, Path);
   public ShowDocumentTommand Show() => new(Endpoint, Path);
   public PrintDocumentTommand Print() => new(Endpoint, Path);
}

public class PrintedDocumentResource(string editor, string path)
{
   public string Editor { get; } = editor;
   public string Path { get; } = path;
}

public class GetDocumentTuery(EndpointId endpoint, string path) : Remotable.NonTransactional.Tueries.EndpointAddressedTuery<DocumentResource>(endpoint)
{
   public string Path { get; } = path;
}

public class OpenDocumentTommand(EndpointId endpoint, string path) : Remotable.AtMostOnce.EndpointAddressedTypermediaTommand<DocumentResource>(endpoint)
{
   public string Path { get; } = path;
}

public class CloseDocumentTommand(EndpointId endpoint, string path) : Remotable.AtMostOnce.EndpointAddressedTypermediaTommand(endpoint)
{
   public string Path { get; } = path;
}

public class PrintDocumentTommand(EndpointId endpoint, string path) : Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand<PrintedDocumentResource>(endpoint)
{
   public string Path { get; } = path;
}

public class ShowDocumentTommand(EndpointId endpoint, string path) : Remotable.NonTransactional.Tommands.EndpointAddressedTypermediaTommand(endpoint)
{
   public string Path { get; } = path;
}

///<summary>Implements the interface with no base class, and is created with no endpoint, which the interface forbids.</summary>
public class UnaddressedTuery : IEndpointAddressedTuery<DocumentResource>
{
   public EndpointId Endpoint => null!;
}
