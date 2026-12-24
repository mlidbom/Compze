using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using static Compze.Must.MustActions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.EndpointLifecycle;

public class When_a_best_effort_handler_is_waiting_for_its_token
{
   [PCT] public async Task stopping_the_sender_leaves_the_handler_running_and_forcing_the_receiver_to_stop_cancels_it()
   {
      await using var host = MatrixEndpointHost.Create();
      var handling = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
      var publisher = host.RegisterEndpoint(new Publisher());
      var receiver = host.RegisterEndpoint(new Receiver(handling));
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await publisher.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyBestEffortTevent());
      var token = await handling.Task.WaitAsync(TimeSpan.FromSeconds(15));

      await publisher.StopAsync();
      token.IsCancellationRequested.Must().BeFalse();
      await receiver.StopAsync(new CancellationToken(canceled: true));
      token.IsCancellationRequested.Must().BeTrue();
      receiver.Stopped.IsCompletedSuccessfully.Must().BeTrue();
   }

   [PCT] public async Task an_independently_cancelled_handler_token_is_reported_even_if_the_receiver_is_stopping()
   {
      await using var host = MatrixEndpointHost.Create();
      var handling = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
      using var independent = new CancellationTokenSource();
      await independent.CancelAsync();
      var publisher = host.RegisterEndpoint(new Publisher());
      var receiver = host.RegisterEndpoint(new Receiver(handling, independent.Token));
      await host.StartAsync();
      await host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      await publisher.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new MyBestEffortTevent());
      await handling.Task.WaitAsync(TimeSpan.FromSeconds(15));

      await receiver.StopAsync(new CancellationToken(canceled: true));
      var reported = await InvokingAsync(() => host.DisposeAsync().AsTask()).Must().ThrowAsync<AggregateException>();
      reported.Which.Flatten().InnerExceptions.OfType<OperationCanceledException>().Single().CancellationToken.Must().Be(independent.Token);
   }

   sealed class Publisher : ExactlyOnceEndpointDeclaration<Publisher>, IEndpointIdentity
   {
      public static string Name => nameof(Publisher);
      public static EndpointId Id { get; } = new(Guid.Parse("b3d328aa-ef3c-4c5c-8e44-d687ee29d501"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
   }

   sealed class Receiver(TaskCompletionSource<CancellationToken> handling, CancellationToken independentCancellation = default) : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      readonly TaskCompletionSource<CancellationToken> _handling = handling;
      readonly CancellationToken _independentCancellation = independentCancellation;
      public static string Name => nameof(Receiver);
      public static EndpointId Id { get; } = new(Guid.Parse("9765bf4a-ef42-4bc4-a4a0-81ab98acd71a"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();
      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) =>
         handle.ForTevent(async (IMyPriceTevent.Quoted _, IUnitOfWorkResolver _, CancellationToken token) =>
         {
            _handling.SetResult(token);
            try { await Task.Delay(TimeSpan.FromSeconds(20), token); }
            catch(OperationCanceledException) when(_independentCancellation.IsCancellationRequested)
            {
               throw new OperationCanceledException(_independentCancellation);
            }
         });
   }
}
