using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Hosting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.Hosting;
using Compze.Threading.Interprocess.ResourceAccess;
using static Compze.Must.MustActions;
using Compze.Tessaging.Tests.Infrastructure.Hosting;

namespace Compze.Tessaging.IntegrationSpecifications.SameMachine;

public class When_a_running_endpoints_registry_becomes_unreadable : UniversalTestBase
{
   readonly TemporaryEndpointRegistry _registry = new();
   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;

   public When_a_running_endpoints_registry_becomes_unreadable()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), MatrixBestEffortEnvironment.WithRegistryParticipation(_registry.Registry));
      _endpoint = _host.RegisterEndpoint(new ListeningEndpoint());
   }

   [PCT] public async Task it_stops_with_the_file_path_and_repair_instructions_and_preserves_every_byte()
   {
      await _host.StartAsync();
      var file = _registry.BackingFile;
      var damagedBytes = _registry.CorruptBackingFile();
      var stopped = await InvokingAsync(() => _endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(30))).Must().ThrowAsync<AggregateException>();
      var failure = stopped.Which.Flatten().InnerExceptions.OfType<InterprocessObjectDeserializationException>().First();
      failure.Message.Must().Contain(file.FullName);
      failure.Message.Must().Contain("stop every process using this file, delete it, then restart");
      _registry.ReadBackingFile().Must().SequenceEqual(damagedBytes);
   }

   protected override async Task DisposeAsyncInternal()
   {
      try { await _host.DisposeAsync(); } //Throws nothing: the endpoint's Stopped task reported the failure it stopped on.
      finally { _registry.Dispose(); }
   }

   sealed class ListeningEndpoint : BestEffortEndpointDeclaration<ListeningEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(ListeningEndpoint);
      public static EndpointId Id { get; } = new(Guid.Parse("ca9d36d9-f76b-4889-89a8-579cb0e47d32"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }
}
