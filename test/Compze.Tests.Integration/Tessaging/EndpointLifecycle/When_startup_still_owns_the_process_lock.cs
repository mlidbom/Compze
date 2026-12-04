using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tests.Integration.SameMachine;
using Compze.Internals.Testing.Utilities.Awaiting;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Tessaging.EndpointLifecycle;

public class When_startup_still_owns_the_process_lock
{
   [PCT] public async Task a_forced_stop_times_out_while_the_registry_holds_startup_and_only_its_eventual_stop_admits_a_successor()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      using var firstRegistry = new EndpointRegistryInATemporaryDirectory();
      using var blockedRegistry = new EndpointRegistryInATemporaryDirectory();
      using var mutex = EndpointRegistryInATemporaryDirectory.OpenMutexIn(blockedRegistry.Directory);
      var environment = new EnvironmentWithRegistries(firstRegistry.Registry, blockedRegistry.Registry);
      var endpoint = new Discoverer().Build(root.CreateCloneContainerBuilder(), environment);
      await using var successor = new Discoverer().Build(root.CreateCloneContainerBuilder(), environment);
      var holding = IThreadGate.NewClosed(WaitTimeout.Infinite);
      var hold = Task.Run(() => mutex.Update(() => holding.AwaitPassThrough()));
      Task startup;
      try
      {
         await holding.AwaitQueueLengthEqualToAsync(1, timeout: WaitTimeout.Seconds(30));
         startup = Task.Run(() => endpoint.StartAsync());
         await firstRegistry.Registry.PollAwaitAsync(it => it.ServerEndpointAddresses.Any());
         var timedOut = await InvokingAsync(() => endpoint.StopAsync(new CancellationToken(canceled: true)).WaitAsync(TimeSpan.FromSeconds(15))).Must().ThrowAsync<TimeoutException>();
         timedOut.Which.Message.Must().Contain("waiting for startup");
         await InvokingAsync(() => successor.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
         endpoint.Stopped.IsCompleted.Must().BeFalse();
      }
      finally
      {
         holding.Open();
         await hold;
      }
      await InvokingAsync(() => startup).Must().ThrowAsync<OperationCanceledException>();
      await InvokingAsync(() => endpoint.Stopped.WaitAsync(TimeSpan.FromSeconds(15))).Must().ThrowAsync<TimeoutException>();
      await InvokingAsync(() => endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<TimeoutException>();
      await successor.StartAsync();
   }

   sealed class EnvironmentWithRegistries(IEndpointAddressAnnouncer firstRegistry, IEndpointAddressAnnouncer blockedRegistry) : IEndpointEnvironment
   {
      readonly IEndpointAddressAnnouncer _firstRegistry = firstRegistry;
      readonly IEndpointAddressAnnouncer _blockedRegistry = blockedRegistry;

      public void Configure(EndpointBuilder builder)
      {
         builder.AnnounceAddressTo(_firstRegistry).AnnounceAddressTo(_blockedRegistry);
         builder.TransportProtocol(registrar => registrar.CurrentTestsEndpointTransport());
         builder.Serializer(registrar => registrar.CurrentTestsSerializersIfNotClonedContainer());
      }
      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder builder) =>
         builder.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(builder.Configuration.Id.ToString()));
   }

   sealed class Discoverer : ExactlyOnceEndpointDeclaration<Discoverer>, IEndpointIdentity
   {
      public static string Name => nameof(Discoverer);
      public static EndpointId Id { get; } = new(Guid.Parse("ccbd8858-6ae5-4c1a-88d4-1612bf1e76d0"));
   }
}
