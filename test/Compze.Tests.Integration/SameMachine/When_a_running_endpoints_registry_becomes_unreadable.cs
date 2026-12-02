using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Hosting;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.Hosting;
using Compze.Tests.Integration.Tessaging.TypeMappings;
using Compze.Threading.Interprocess.ResourceAccess;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.SameMachine;

public class When_a_running_endpoints_registry_becomes_unreadable : UniversalTestBase
{
   readonly EndpointRegistryInATemporaryDirectory _registry = new();
   readonly IEndpointHost _host;
   readonly BestEffortEndpoint _endpoint;

   public When_a_running_endpoints_registry_becomes_unreadable()
   {
      _host = EndpointHost.Production.Create(() => TestEnv.DIContainer.CreateTestingContainerBuilder(), CurrentTestsBestEffortEnvironment.ParticipatingIn(_registry.Registry));
      _endpoint = _host.RegisterEndpoint(new ListeningEndpoint());
   }

   [PCT] public async Task it_stops_with_the_file_path_and_repair_instructions_and_preserves_every_byte()
   {
      await _host.StartAsync();
      var file = _registry.BackingFile;
      var damagedBytes = DamageTheRegistry(file);
      var stopped = await InvokingAsync(() => _endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(30))).Must().ThrowAsync<AggregateException>();
      var failure = stopped.Which.Flatten().InnerExceptions.OfType<InterprocessObjectDeserializationException>().First();
      failure.Message.Must().Contain(file.FullName);
      failure.Message.Must().Contain("stop every process using this file, delete it, then restart");
      (await File.ReadAllBytesAsync(file.FullName, Xunit.TestContext.Current.CancellationToken)).Must().SequenceEqual(damagedBytes);
   }

   byte[] DamageTheRegistry(FileInfo file)
   {
      using var mutex = EndpointRegistryInATemporaryDirectory.OpenMutexIn(_registry.Directory);
      return mutex.Update(() =>
      {
         using(var stream = file.Open(FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
            stream.Write([1, 0, 0, 0, 0xff]);
         return File.ReadAllBytes(file.FullName);
      });
   }

   protected override async Task DisposeAsyncInternal()
   {
      try { await InvokingAsync(async () => await _host.DisposeAsync()).Must().ThrowAsync<AggregateException>(); }
      finally { _registry.Dispose(); }
   }

   sealed class ListeningEndpoint : BestEffortEndpointDeclaration<ListeningEndpoint>, IEndpointIdentity
   {
      public static string Name => nameof(ListeningEndpoint);
      public static EndpointId Id { get; } = new(Guid.Parse("ca9d36d9-f76b-4889-89a8-579cb0e47d32"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }
}
