using Compze.Contracts.Exceptions;
using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.EndpointCatalog;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.InternalSpecifications;

public partial class When_forced_stop_races_an_inbox_failure
{
   [PCT] public async Task a_failed_writer_shutdown_keeps_the_process_lock_after_endpoint_disposal()
   {
      var builder = TestEnv.DIContainer.CreateTestingContainerBuilder();
      builder.Registrar.CurrentTestsDbPoolIfNotCloneContainer();
      await using var root = builder.Build();
      await using var retiring = CurrentTestsEndpointHost.Create(root);
      var endpoint = retiring.RegisterEndpoint(new Receiver());
      await retiring.StartAsync();
      var processLock = endpoint.ServiceLocator.Resolve<EndpointProcessLock>();
      try
      {
         //Force the real durable-sending phase to fail its state assertion on its second stop.
         await endpoint.ServiceLocator.Resolve<IOutbox>().StopAsync();
         var failure = (await InvokingAsync(() => endpoint.StopAsync()).Must().ThrowAsync<StateAssertionFailedException>()).Which;
         (await InvokingAsync(() => endpoint.DisposeAsync().AsTask()).Must().ThrowAsync<StateAssertionFailedException>()).Which.Must().Be(failure);
         await using var successor = CurrentTestsEndpointHost.Create(root);
         var contender = successor.RegisterEndpoint(new Receiver());
         await InvokingAsync(() => contender.StartAsync()).Must().ThrowAsync<EndpointAlreadyRunningInAnotherProcessException>();
      }
      finally
      {
         //The specification stopped the outbox itself and sent no work. Release its own hold after proving refusal.
         await processLock.ReleaseAsync();
      }
   }

   [PCT] public async Task a_fatal_stop_reports_the_failure_and_retained_lock_while_the_inbox_handler_is_still_running()
   {
      await using var host = CurrentTestsEndpointHost.Create();
      var receiver = new Receiver { Failure = new InvalidOperationException("Handler released during forced stop") };
      var endpoint = host.RegisterEndpoint(receiver);
      var sql = endpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await sql.InitAsync();
      await AdmitAsync(endpoint, sql, new MyExactlyOnceTommandWhoseHandlerKeepsFailing(), new EndpointId(Guid.NewGuid()), 1);
      await host.StartAsync();
      var handlerToken = await receiver.Entered.Task.WaitAsync(Patience);
      var cancelled = NewSignal();
      using var observe = handlerToken.Register(() => cancelled.TrySetResult());
      var fatal = new IOException("The endpoint lost its infrastructure connection.");
      TimeoutException timeout;
      var laterFailure = new IOException("Another failure occurred during cleanup.");
      try
      {
         endpoint.ServiceLocator.Resolve<FatalFailures>().Report(fatal);
         await cancelled.Task.WaitAsync(Patience);
         var early = (await InvokingAsync(() => endpoint.Stopped.WaitAsync(Patience)).Must().ThrowAsync<EndpointStoppedOnFatalFailureException>()).Which;
         early.Message.Must().Contain(Receiver.Name).Contain("Work is still running").Contain("process lock is still held");
         timeout = (await InvokingAsync(() => endpoint.StopAsync().WaitAsync(Patience)).Must().ThrowAsync<TimeoutException>()).Which;
         early.Flatten().InnerExceptions.Must().SequenceEqual([fatal, timeout]);
         (await InvokingAsync(() => host.Stopped.WaitAsync(Patience)).Must().ThrowAsync<EndpointStoppedOnFatalFailureException>()).Which.Must().Be(early);
         endpoint.StoppingFinished.IsCompleted.Must().BeFalse();
         endpoint.ServiceLocator.Resolve<FatalFailures>().Report(laterFailure);
      }
      finally { receiver.Release.TrySetResult(); }

      var finished = (await InvokingAsync(() => endpoint.StoppingFinished.WaitAsync(Patience)).Must().ThrowAsync<EndpointStoppedOnFatalFailureException>()).Which;
      finished.Flatten().InnerExceptions.Must().SequenceEqual([fatal, laterFailure, timeout]);
      (await InvokingAsync(() => endpoint.StopAsync()).Must().ThrowAsync<EndpointStoppedOnFatalFailureException>()).Which.Must().Be(finished);
      var disposal = (await InvokingAsync(() => host.DisposeWithoutWaitingForEndpointsToBeAtRestAsync()).Must().ThrowAsync<AggregateException>()).Which;
      disposal.Flatten().InnerExceptions.Contains(laterFailure).Must().BeTrue();
   }
}
