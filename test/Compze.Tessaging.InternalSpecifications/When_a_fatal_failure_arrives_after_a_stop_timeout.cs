using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.InternalSpecifications;

public class When_a_fatal_failure_arrives_after_a_stop_timeout
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   [PCT] public async Task the_host_reports_the_fatal_failure_before_its_other_endpoint_stops_and_the_lock_stays_held_until_cleanup()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      await using var host = CurrentTestsEndpointHost.Create(root);
      var first = new HeldTuery();
      var second = new HeldTuery();
      var endpoint = host.RegisterEndpoint(new Owner(first));
      var other = host.RegisterEndpoint(new Sibling(second));
      await host.StartAsync();
      var running = CallAsync(endpoint);
      var otherRunning = CallAsync(other);
      var fatal = new IOException("Infrastructure failed while the stop was already waiting.");
      try
      {
         await Task.WhenAll(first.Entered.Task, second.Entered.Task).WaitAsync(Patience);
         var timeout = (await InvokingAsync(() => endpoint.StopAsync(new CancellationToken(canceled: true)).WaitAsync(Patience))
                             .Must().ThrowAsync<TimeoutException>()).Which;
         endpoint.Stopped.IsCompleted.Must().BeFalse();
         host.Stopped.IsCompleted.Must().BeFalse();
         endpoint.ServiceLocator.Resolve<FatalFailures>().Report(fatal);
         var failure = (await InvokingAsync(() => endpoint.Stopped.WaitAsync(Patience)).Must().ThrowAsync<StoppedOnFatalFailureException>()).Which;
         failure.Flatten().InnerExceptions.Must().SequenceEqual([fatal, timeout]);
         failure.Message.Must().Contain("loopback").Contain("process lock is still held");
         (await InvokingAsync(() => host.Stopped.WaitAsync(Patience)).Must().ThrowAsync<StoppedOnFatalFailureException>()).Which.Must().Be(failure);
         other.Stopped.IsCompleted.Must().BeFalse();

         second.Release.TrySetResult();
         await otherRunning.WaitAsync(Patience);
         await other.Stopped.WaitAsync(Patience);
         (await InvokingAsync(() => endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<TimeoutException>()).Which.Must().Be(timeout);
         var disposal = (await InvokingAsync(() => host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync()).Must().ThrowAsync<AggregateException>()).Which;
         disposal.Flatten().InnerExceptions.Contains(timeout).Must().BeTrue();
         await using var competingHost = CurrentTestsEndpointHost.Create(root);
         var competingEndpoint = competingHost.RegisterEndpoint(new Owner(new HeldTuery()));
         await InvokingAsync(() => competingEndpoint.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
      }
      finally
      {
         first.Release.TrySetResult();
         second.Release.TrySetResult();
      }

      await first.Finished.Task.WaitAsync(Patience);
      await InvokingAsync(() => running.WaitAsync(Patience)).Must().ThrowAsync<TessageOutcomeUnknownException>();
      await InvokingAsync(() => endpoint.StoppingFinished.WaitAsync(Patience)).Must().ThrowAsync<StoppedOnFatalFailureException>();
      //Join the automatic release before starting the successor. IEndpoint.StopAsync and IEndpoint.Stopped already reported the failures.
      await host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync();
      await using var successorHost = CurrentTestsEndpointHost.Create(root);
      successorHost.RegisterEndpoint(new Owner(new HeldTuery()));
      await successorHost.StartAsync();
   }

   static Task<TueryAnswer> CallAsync(Endpoint endpoint) =>
      endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new TueryOnlyADownPeerServes());

   sealed class HeldTuery
   {
      internal TaskCompletionSource Entered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal TaskCompletionSource Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
      internal void Register(ITueryHandlerRegistrar registrar) =>
         registrar.ForTuery<TueryOnlyADownPeerServes, TueryAnswer>(async (_, scope) =>
         {
            Entered.SetResult();
            await Release.Task.WaitAsync(TimeSpan.FromSeconds(45));
            scope.Resolve<IRemoteTypermediaCall>();
            Finished.SetResult();
            return new TueryAnswer();
         });
   }

   sealed class Owner(HeldTuery tuery) : ExactlyOnceEndpointDeclaration<Owner>, IEndpointIdentity
   {
      readonly HeldTuery _tuery = tuery;
      public static string Name => "OwnsLockDuringFatalStop";
      public static EndpointId Id { get; } = new(Guid.Parse("74a9d8b8-fea6-42cb-8fe1-9491677b296e"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => _tuery.Register(handle);
   }

   sealed class Sibling(HeldTuery tuery) : BestEffortEndpointDeclaration<Sibling>, IEndpointIdentity
   {
      readonly HeldTuery _tuery = tuery;
      public static string Name => "OtherEndpointDuringFatalStop";
      public static EndpointId Id { get; } = new(Guid.Parse("5a03531e-c6fd-4292-a6af-db1e3be61be8"));
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => _tuery.Register(handle);
   }
}
