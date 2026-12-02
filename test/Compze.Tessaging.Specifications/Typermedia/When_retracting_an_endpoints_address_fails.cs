using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Hosting.SameMachine;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public class When_retracting_an_endpoints_address_fails
{
   [PCT] public async Task the_failed_stop_refuses_loopback_before_the_container_is_disposed()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      Receiver declaration;
      BestEffortEndpoint endpoint;
      using(var registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Guid.NewGuid().ToString(),
               Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "Compze", "Tests", "EndpointRegistry"))))
      {
         declaration = new Receiver(registry);
         endpoint = host.RegisterEndpoint(declaration);
         await host.StartAsync();
         registry.ServerEndpointAddresses.Contains(endpoint.Address!).Must().BeTrue();
         registry.Delete();
      }

      var navigator = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      (await navigator.GetAsync(new TheAnswerTuery())).Value.Must().Be(1);

      try
      {
         await InvokingAsync(() => endpoint.StopAsync()).Must().ThrowAsync<ObjectDisposedException>();
         await InvokingAsync(() => navigator.GetAsync(new TheAnswerTuery())).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
         declaration.HandlerEntries.Must().Be(1);
      }
      finally
      {
         await InvokingAsync(async () => await endpoint.DisposeAsync()).Must().ThrowAsync<ObjectDisposedException>();
      }
   }

   sealed class Receiver(InterprocessEndpointRegistry registry) : BestEffortEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => nameof(Receiver);
      public static EndpointId Id { get; } = new(Guid.Parse("7d7e7147-270f-4568-aeee-d5fe4280b6b9"));
      internal int HandlerEntries;
      protected override void Declare(BestEffortEndpointBuilder endpoint) => endpoint.AnnounceAddressTo(registry);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery((TheAnswerTuery _) => new NumberResource { Value = Interlocked.Increment(ref HandlerEntries) });
   }
}
