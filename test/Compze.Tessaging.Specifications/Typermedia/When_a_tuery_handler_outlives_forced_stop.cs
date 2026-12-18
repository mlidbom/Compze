using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public class When_a_tuery_handler_outlives_forced_stop
{
   [PCT] public async Task disposal_keeps_the_lock_for_the_live_handler_then_releases_the_container_without_a_retry()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      await using var host = CurrentTestsEndpointHost.Create(root);
      var declaration = new Receiver();
      var endpoint = host.RegisterEndpoint(declaration);
      await host.StartAsync();
      var component = endpoint.ServiceLocator.Resolve<DisposalRecorder>();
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
         failure.Message.Must().Contain(Receiver.Name).Contain("remote executions").Contain("releases its resources");
         endpoint.Stopped.IsCompleted.Must().BeFalse();
         (await InvokingAsync(() => graceful).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(failure);
         var loopback = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
         await InvokingAsync(() => loopback.GetAsync(new TheAnswerTuery())).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
         (await InvokingAsync(() => endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(failure);
         component.DisposedOnThreadPool.Task.IsCompleted.Must().BeFalse();
         await using var contender = CurrentTestsEndpointHost.Create(root);
         var competingEndpoint = contender.RegisterEndpoint(new Receiver());
         await InvokingAsync(() => competingEndpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
      }
      finally { declaration.Release.TrySetResult(); }

      await declaration.ScopeSurvived.Task.WaitAsync(patience);
      (await InvokingAsync(() => endpoint.Stopped.WaitAsync(patience)).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(failure);
      (await component.DisposedOnThreadPool.Task.WaitAsync(patience)).Must().BeTrue();
      await endpoint.DisposeAsync();
      await using var successor = CurrentTestsEndpointHost.Create(root);
      successor.RegisterEndpoint(new Receiver());
      await successor.StartAsync();
   }

   [PCT] public async Task a_host_whose_disposal_timed_out_releases_its_endpoint_then_its_root_without_a_retry()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer().CurrentTestsSerializersIfNotClonedContainer();
      builder.Registrar.Register(Singleton.For<RootComponent>().DelegateToParentServiceLocatorWhenCloning().CreatedBy(() => new RootComponent()));
      await using var host = TestingEndpointHost.Create(builder, registrar => registrar.CurrentTestsEndpointTransport(),
                                                        it => it.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(it.Configuration.Id.ToString())));
      var declaration = new Receiver();
      var endpoint = host.RegisterEndpoint(declaration);
      await host.StartAsync();
      var root = endpoint.ServiceLocator.Resolve<RootComponent>();
      var component = endpoint.ServiceLocator.Resolve<DisposalRecorder>();
      var call = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TheAnswerTuery());
      var patience = TimeSpan.FromSeconds(15);
      try
      {
         await declaration.Entered.Task.WaitAsync(patience);
         var disposal = host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
         var stop = endpoint.StopAsync(new CancellationToken(canceled: true));
         var timeout = (await InvokingAsync(() => stop.WaitAsync(patience)).Must().ThrowAsync<TimeoutException>()).Which;
         var failure = (await InvokingAsync(() => disposal.WaitAsync(patience)).Must().ThrowAsync<AggregateException>()).Which;
         failure.Flatten().InnerExceptions.Must().SequenceEqual([timeout]);
         component.DisposedOnThreadPool.Task.IsCompleted.Must().BeFalse();
         root.Disposed.Task.IsCompleted.Must().BeFalse();
      }
      finally { declaration.Release.TrySetResult(); }

      await InvokingAsync(() => call.WaitAsync(patience)).Must().ThrowAsync<TessageOutcomeUnknownException>();
      await root.Disposed.Task.WaitAsync(patience);
      component.DisposedOnThreadPool.Task.IsCompletedSuccessfully.Must().BeTrue();
   }

   [PCT] public async Task later_disposals_join_the_release_and_report_its_failure_instead_of_the_timeout()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var declaration = new Receiver();
      var endpoint = host.RegisterEndpoint(declaration);
      await host.StartAsync();
      var component = endpoint.ServiceLocator.Resolve<DisposalRecorder>();
      var failure = new InvalidOperationException("The component failed to dispose.");
      component.Failure = failure;
      var call = endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TheAnswerTuery());
      var patience = TimeSpan.FromSeconds(15);
      Task joining;
      try
      {
         await declaration.Entered.Task.WaitAsync(patience);
         var disposal = endpoint.DisposeAsync().AsTask();
         var stop = endpoint.StopAsync(new CancellationToken(canceled: true));
         var timeout = (await InvokingAsync(() => stop.WaitAsync(patience)).Must().ThrowAsync<TimeoutException>()).Which;
         (await InvokingAsync(() => disposal).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(timeout);
         joining = endpoint.DisposeAsync().AsTask();
         joining.IsCompleted.Must().BeFalse();
      }
      finally { declaration.Release.TrySetResult(); }

      await InvokingAsync(() => call.WaitAsync(patience)).Must().ThrowAsync<TessageOutcomeUnknownException>();
      (await InvokingAsync(() => joining.WaitAsync(patience)).Must().ThrowAsync<InvalidOperationException>()).Which.Must().Be(failure);
      var reported = (await InvokingAsync(host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync).Must().ThrowAsync<AggregateException>()).Which;
      reported.Flatten().InnerExceptions.Must().SequenceEqual([failure]);
   }

   sealed class RootComponent : IDisposable
   {
      internal TaskCompletionSource Disposed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      public void Dispose() => Disposed.SetResult();
   }

   sealed class DisposalRecorder : IDisposable
   {
      internal TaskCompletionSource<bool> DisposedOnThreadPool { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal Exception? Failure { get; set; }
      public void Dispose()
      {
         DisposedOnThreadPool.SetResult(Thread.CurrentThread.IsThreadPoolThread);
         if(Failure != null) throw Failure;
      }
   }

   sealed class Receiver : ExactlyOnceEndpointDeclaration<Receiver>, IEndpointIdentity
   {
      public static string Name => "HeldTypermedia";
      public static EndpointId Id { get; } = new(Guid.Parse("c520e04d-70d1-438b-ab4c-e16dcce1a6f6"));
      internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource ScopeSurvived { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireTessagingSpecificationTypeMappings();
         registrar.Register(Singleton.For<DisposalRecorder>().CreatedBy(() => new DisposalRecorder()));
      }
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery<TheAnswerTuery, NumberResource>(async (_, scope) =>
         {
            await using var observer = scope.Resolve<IRemoteTypermediaCall>().CancellationToken.Register(() => Cancelled.TrySetResult());
            Entered.SetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(30));
            //The scope must still serve the work whose stop attempt timed out.
            scope.Resolve<IRemoteTypermediaCall>().CancellationToken.IsCancellationRequested.Must().BeTrue();
            ScopeSurvived.SetResult();
            return new NumberResource();
         });
   }
}
