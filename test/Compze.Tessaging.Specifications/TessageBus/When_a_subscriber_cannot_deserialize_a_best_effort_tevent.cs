using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Specifications.TessageBus;

public class When_a_subscriber_cannot_deserialize_a_best_effort_tevent
{
   [PCT] public async Task its_Stopped_task_faults_with_the_deserialization_failure()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var publisher = host.RegisterEndpoint(new Publisher());
      var subscriber = host.RegisterEndpoint(new Subscriber());
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();

      publisher.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(work =>
         work.Resolve<IUnitOfWorkTeventPublisher>().Publish(new TeventWithFailingSetter()));
      //Awaited, so disposing the host doesn't throw it: the host's disposal throws only what went wrong besides, such as a stop that timed out.
      var fault = await host.AwaitFatalStopAsync(subscriber, TimeSpan.FromSeconds(15));
      fault.ToString().Must().Contain(TeventWithFailingSetter.Failure);
   }

   class Publisher : BestEffortEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => "Publisher";
      public static EndpointId Id { get; } = new(Guid.Parse("a4cc20e3-e099-46a1-b302-8ce9a91033ad"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
   }

   class Subscriber : BestEffortEndpointDeclaration<Subscriber>, IEndpointIdentity
   {
      public static string Name => "Subscriber";
      public static EndpointId Id { get; } = new(Guid.Parse("bfa01a69-5047-48aa-936b-076b8c81d2d7"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent((IRemotableTevent _, IUnitOfWorkResolver _) => {});
   }
}
