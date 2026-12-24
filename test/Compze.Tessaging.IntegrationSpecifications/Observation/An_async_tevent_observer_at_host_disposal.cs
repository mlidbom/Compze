using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using static Compze.Must.MustActions;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tessaging.IntegrationSpecifications.InProcess;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.Observation;

///<summary>The testing host's disposal contract for tevent observation holds for an async observer as it does for a<br/>
/// synchronous one (<see cref="Tevent_observation_at_host_disposal_tests"/>): disposal waits for an observation in flight,<br/>
/// and a throwing observer's failure is rethrown when the host disposes.</summary>
public class An_async_tevent_observer_at_host_disposal : UniversalTestBase
{
#pragma warning disable CA2213 // Disposed in DisposeAsyncInternal through the base lifecycle, which the analyzer cannot see
   private protected TestingEndpointHost Host = null!;
#pragma warning restore CA2213
   ExactlyOnceEndpoint _endpoint = null!;

   //TestingEndpointHost.DisposeAsync is idempotent, so the specifications that dispose the host themselves are not disturbed by this second call.
   protected override async Task DisposeAsyncInternal() => await Host.DisposeAsync();

   private protected async Task StartHostWithObservingEndpointAsync(Func<IMyGreetingTevent.Requested, Task> observer)
   {
      Host = MatrixEndpointHost.Create();
      _endpoint = Host.RegisterEndpoint(new AsyncObservingEndpointDeclaration(observer));
      await Host.StartAsync();
   }

   private protected void PublishObservedTevent() =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
         unitOfWork.Resolve<IUnitOfWorkTeventPublisher>().Publish(new MySpecialGreetingRequestedTevent()));

   class AsyncObservingEndpointDeclaration : ExactlyOnceEndpointDeclaration<AsyncObservingEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "AsyncObserving";
      public static EndpointId Id => new(Guid.Parse("7C3E9A21-5B8D-4F16-A0E4-92D1C6B8F357"));

      readonly Func<IMyGreetingTevent.Requested, Task> _observer;
      internal AsyncObservingEndpointDeclaration(Func<IMyGreetingTevent.Requested, Task> observer) => _observer = observer;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) =>
         handle.ForTuery((MyTuery _) => new MyTueryResult());

      protected override void ObserveTevents(ITeventObservationRegistrar observe) =>
         observe.ForTevent<IMyGreetingTevent.Requested>((tevent, _) => _observer(tevent));
   }

   public class that_navigates_loopback_during_the_drain : An_async_tevent_observer_at_host_disposal
   {
      [PCT] public async Task an_observer_can_navigate_loopback_after_listening_stops_and_loopback_closes_after_the_observer_drains()
      {
         var observing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
         var navigate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
         await StartHostWithObservingEndpointAsync(async _ =>
         {
            observing.TrySetResult();
            await navigate.Task;
            await _endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new MyTuery());
         });
         PublishObservedTevent();
         using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
         await observing.Task.WaitAsync(timeout.Token);
         var stopping = _endpoint.StopAsync();
         try
         {
            while(_endpoint.Address != null) await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
         }
         finally { navigate.TrySetResult(); }
         await stopping.WaitAsync(timeout.Token);
         var navigator = _endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
         await InvokingAsync(() => navigator.GetAsync(new MyTuery())).Must().ThrowAsync<EndpointStoppingBeforeExecutionException>();
      }
   }

   public class that_awaits_a_closed_gate_when_the_host_disposes : An_async_tevent_observer_at_host_disposal
   {
      readonly IThreadGate _observerGate = IThreadGate.NewClosed(WaitTimeout.Seconds(10), nameof(_observerGate));
      bool _disposalCompletedBeforeObserverRelease;

      protected override async Task InitializeAsyncInternal()
      {
         await StartHostWithObservingEndpointAsync(_ => _observerGate.AwaitPassThroughAsync());
         PublishObservedTevent();

         var disposal = Host.DisposeAsync().AsTask();
         await _observerGate.AwaitQueueLengthEqualToAsync(1);
         //Time enough for a disposal that did not wait for the observation to complete.
         _disposalCompletedBeforeObserverRelease = await disposal.CompletesWithinAsync(TimeSpan.FromMilliseconds(500));
         _observerGate.Open();
         await disposal;
      }

      [PCT] public void the_disposal_does_not_complete_while_the_observer_awaits() => _disposalCompletedBeforeObserverRelease.Must().BeFalse();
      [PCT] public void the_observation_completes_before_the_disposal_does() => _observerGate.Passed.Must().Be(1);
   }

   public class that_throws_after_an_await : An_async_tevent_observer_at_host_disposal
   {
      readonly InvalidOperationException _observerException = new("5D1A8E37-2C94-4B6F-8A03-E7F2B9C4D618");
      AggregateException? _rethrownAtDisposal;

      protected override async Task InitializeAsyncInternal() =>
         await CompzeLogger.SuppressLoggingWhileRunningAsync(async () =>
         {
            await StartHostWithObservingEndpointAsync(async _ =>
            {
               await Task.Yield();
               throw _observerException;
            });
            PublishObservedTevent();

            try
            {
               await Host.DisposeAsync();
            }
            catch(AggregateException exception)
            {
               _rethrownAtDisposal = exception;
            }
         });

      [PCT] public void its_failure_is_rethrown_when_the_host_disposes() =>
         _rethrownAtDisposal.Must().NotBeNull().Actual.Flatten().InnerExceptions.Must().Satisfy(it => it.Contains(_observerException));
   }
}
