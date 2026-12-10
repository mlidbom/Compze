using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public class When_a_tuery_handler_outlives_forced_stop
{
   [PCT] public async Task disposal_preserves_the_live_handler_and_process_lock_and_can_finish_after_the_handler_exits()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      await using var host = CurrentTestsEndpointHost.Create(root);
      var declaration = new Receiver();
      var endpoint = host.RegisterEndpoint(declaration);
      await host.StartAsync();
      await using var client = await CurrentTestsTypermediaClient.ConnectToAsync(endpoint.Address!, registrar => registrar.RequireTessagingSpecificationTypeMappings());
      var call = client.Navigator.GetAsync(new TheAnswerTuery());
      var patience = TimeSpan.FromSeconds(15);
      await declaration.Entered.Task.WaitAsync(patience);
      TimeoutException failure;
      try
      {
         var graceful = endpoint.StopAsync();
         var stopping = endpoint.StopAsync(new CancellationToken(canceled: true));
         await declaration.Cancelled.Task.WaitAsync(patience);
         await InvokingAsync(() => call.WaitAsync(patience)).Must().ThrowAsync<TessageOutcomeUnknownException>();
         failure = (await InvokingAsync(() => stopping.WaitAsync(patience)).Must().ThrowAsync<TimeoutException>()).Which;
         failure.Message.Must().Contain(Receiver.Name).Contain("remote executions");
         endpoint.Stopped.IsCompleted.Must().BeFalse();
         (await InvokingAsync(() => graceful).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(failure);
         var loopback = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
         await InvokingAsync(() => loopback.GetAsync(new TheAnswerTuery())).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
         await InvokingAsync(() => endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<TimeoutException>();
         var deferred = (await InvokingAsync(() => host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync()).Must().ThrowAsync<AggregateException>()).Which;
         deferred.Flatten().InnerExceptions.Contains(failure).Must().BeTrue();
         await using var contender = CurrentTestsEndpointHost.Create(root);
         var competingEndpoint = contender.RegisterEndpoint(new Receiver());
         await InvokingAsync(() => competingEndpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
      }
      finally { declaration.Release.TrySetResult(); }

      await declaration.ScopeSurvived.Task.WaitAsync(patience);
      (await InvokingAsync(() => endpoint.Stopped.WaitAsync(patience)).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(failure);
      //The handler finished, so the host's disposal, retried, disposes the endpoint, which releases the lock, last.
      await host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync(); //Throws nothing: the stop threw the timeout, and Stopped reported it.
      await using var successor = CurrentTestsEndpointHost.Create(root);
      successor.RegisterEndpoint(new Receiver());
      await successor.StartAsync();
   }

   sealed class Receiver : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "HeldTypermedia";
      public static EndpointId Id { get; } = new(Guid.Parse("c520e04d-70d1-438b-ab4c-e16dcce1a6f6"));
      internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource ScopeSurvived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<TheAnswerTuery, NumberResource>(async (_, scope) =>
         {
            using var observer = scope.Resolve<IRemoteTypermediaCall>().CancellationToken.Register(() => Cancelled.TrySetResult());
            Entered.SetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(30));
            //The scope must still serve the work whose stop attempt timed out.
            scope.Resolve<IRemoteTypermediaCall>().CancellationToken.IsCancellationRequested.Must().BeTrue();
            ScopeSurvived.SetResult();
            return new NumberResource();
         });
   }
}
