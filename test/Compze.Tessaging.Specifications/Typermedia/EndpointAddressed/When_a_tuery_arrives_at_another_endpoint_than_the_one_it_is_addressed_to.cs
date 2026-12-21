using System.Text.Json;
using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;

///<summary>As when the address a sender knew an endpoint by has since been taken over by another endpoint that handles the same types.<br/>
/// No navigator sends a tuery to an endpoint it isn't addressed to, so the specification writes the request itself.</summary>
public class When_a_tuery_arrives_at_another_endpoint_than_the_one_it_is_addressed_to : UniversalTestBase
{
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly EditorEndpointDeclaration<FirstEditor> _firstEditor = new();
   readonly BestEffortEndpoint _firstEditorEndpoint;

   public When_a_tuery_arrives_at_another_endpoint_than_the_one_it_is_addressed_to() => _firstEditorEndpoint = _host.RegisterEndpoint(_firstEditor);

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();
   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   async Task<byte> SendToFirstEditorAsync(EndpointId addressedEndpoint)
   {
      using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
      var typeId = _firstEditorEndpoint.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(DocumentTuery)).CanonicalString;
      var tuery = JsonSerializer.Serialize(new { Endpoint = addressedEndpoint, Path = "a.md" });

      await using var connection = await TestClientConnection.OpenAsync(_firstEditorEndpoint.Address!, timeout.Token);
      await connection.IntroduceAndAwaitAcceptanceAsync(Guid.NewGuid(), connectionNumber: 1, timeout.Token);
      await connection.Stream.WriteAsync(FramedConnectionWire.EncodeTueryFrame(1, typeId, nameof(DocumentTuery), tuery), timeout.Token);
      return (await connection.ReadOutcomeAsync(timeout.Token)).Outcome;
   }

   [PCT] public async Task the_endpoint_rejects_it_before_running_its_handler()
   {
      (await SendToFirstEditorAsync(SecondEditor.Id)).Must().Be(FramedConnectionWire.RejectedBeforeExecution);
      _firstEditor.Handled.Must().BeEmpty();
   }

   [PCT] public async Task while_the_same_request_addressed_to_the_endpoint_runs_its_handler()
   {
      (await SendToFirstEditorAsync(FirstEditor.Id)).Must().Be(FramedConnectionWire.Success);
      _firstEditor.Handled.Must().SequenceEqual(["get a.md"]);
   }
}
