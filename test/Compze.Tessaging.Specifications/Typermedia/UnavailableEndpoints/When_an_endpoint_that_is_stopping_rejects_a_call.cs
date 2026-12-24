using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Server's stop has begun and goes on until the specification ends, so the Server rejects each of the Caller's calls.</summary>
public abstract class When_an_endpoint_that_is_stopping_rejects_a_call : ReplacedServerSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      await Server.BeginStopAsync();
   }

   public class and_the_endpoints_next_process_starts : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      ///<summary>The next process starts only once the Server has rejected the call.</summary>
      async Task AssertExecutedOnceByTheNextProcessAsync<TResult>(string tessageType, Func<IRemotableTypermediaNavigator, Task<TResult>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         var next = await StartServerInstanceAsync();
         await DiscoverNextProcessAsync(next);

         await outcome.WaitAsync(WaitTimeout);
         next.Executed.Must().SequenceEqual([tessageType]);
         Server.Executed.Must().BeEmpty();
      }

      [PCT] public Task it_executes_an_asynchronous_tuery_once() =>
         AssertExecutedOnceByTheNextProcessAsync(nameof(NumberTuery), navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task it_executes_a_synchronous_tuery_once() =>
         AssertExecutedOnceByTheNextProcessAsync(nameof(NumberTuery), navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public Task it_executes_an_asynchronous_tommand_with_a_result_once() =>
         AssertExecutedOnceByTheNextProcessAsync(nameof(RecordNumberTommand), navigator => navigator.PostAsync(RecordNumberTommand.Create(1)));

      [PCT] public Task it_executes_a_synchronous_tommand_with_a_result_once() =>
         AssertExecutedOnceByTheNextProcessAsync(nameof(RecordNumberTommand), navigator => CallSynchronously(() => navigator.Post(RecordNumberTommand.Create(1))));

      [PCT] public Task it_executes_an_asynchronous_tommand_without_a_result_once() =>
         AssertExecutedOnceByTheNextProcessAsync(nameof(RecordNumberVoidTommand), async navigator =>
         {
            await navigator.PostAsync(RecordNumberVoidTommand.Create(1));
            return "posted";
         });

      [PCT] public Task it_executes_a_synchronous_tommand_without_a_result_once() =>
         AssertExecutedOnceByTheNextProcessAsync(nameof(RecordNumberVoidTommand), navigator => CallSynchronously(() =>
         {
            navigator.Post(RecordNumberVoidTommand.Create(1));
            return "posted";
         }));
   }

   ///<summary>The Caller discovers the Server through a relay, whose address stays the same when the relay leads to the Server's next process.</summary>
   public class and_the_endpoints_next_process_listens_at_the_same_address : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      DeliveryRelay _relay = null!;

      protected override async Task<EndpointAddress> GetDiscoveredAddressAsync(BestEffortEndpoint server)
      {
         _relay = await DeliveryRelay.StartAsync(server.Address!);
         return _relay.Address;
      }

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         await _relay.DisposeAsync();
      }

      async Task AssertExecutedOnceByTheNextProcessAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         var next = await StartServerInstanceAsync();
         _relay.Destination = next.Endpoint.Address!;
         //The Caller asks again who listens at the address. That ends its connection through the relay to the stopping process.
         _relay.Interrupt(DeliveryRelay.Exchange.Advertisement, DeliveryRelay.At.Request).Drop();
         await ReconcileUntilCompletedAsync(outcome);

         next.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
         Server.Executed.Must().BeEmpty();
      }

      [PCT] public Task it_executes_an_asynchronous_tuery_once() => AssertExecutedOnceByTheNextProcessAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task it_executes_a_synchronous_tuery_once() => AssertExecutedOnceByTheNextProcessAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));
   }

   public class and_no_next_process_of_the_endpoint_starts : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      async Task AssertFailsWhenTheTimeoutEndsAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         Clock.Advance(HandlerTimeout - TimeSpan.FromSeconds(1));
         AssertStillWaiting(outcome);
         Clock.Advance(TimeSpan.FromSeconds(1));
         (await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome)).Message.Must().Contain(ServerDeclaration.Id.ToString())
                                                                              .Contain("known and currently down");
         Server.Executed.Must().BeEmpty();
      }

      [PCT] public Task an_asynchronous_call_fails_when_the_handler_availability_timeout_ends_saying_that_the_endpoint_is_down() =>
         AssertFailsWhenTheTimeoutEndsAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task a_synchronous_call_fails_when_the_handler_availability_timeout_ends_saying_that_the_endpoint_is_down() =>
         AssertFailsWhenTheTimeoutEndsAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      async Task AssertCancellingEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, CancellationToken, Task<NumberResource>> call)
      {
         using var caller = new CancellationTokenSource();
         var outcome = await StartWaitingCallAsync(navigator => call(navigator, caller.Token));
         await caller.CancelAsync();
         var cancellation = await GetFailureAsync<RemoteCallCanceledException>(outcome);
         cancellation.MayHaveExecuted.Must().BeFalse();
         cancellation.CancellationToken.Must().Be(caller.Token);
      }

      [PCT] public Task cancelling_an_asynchronous_call_ends_its_wait_saying_that_it_was_not_executed() =>
         AssertCancellingEndsTheWaitAsync((navigator, cancellationToken) => navigator.GetAsync(new NumberTuery(), cancellationToken));

      [PCT] public Task cancelling_a_synchronous_call_ends_its_wait_saying_that_it_was_not_executed() =>
         AssertCancellingEndsTheWaitAsync((navigator, cancellationToken) => CallSynchronously(() => navigator.Get(new NumberTuery(), cancellationToken)));

      async Task AssertTheDeadlineEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, RemoteCallDeadline, Task<NumberResource>> call)
      {
         var deadline = RemoteCallDeadline.Seconds(10, Clock);
         var outcome = await StartWaitingCallAsync(navigator => call(navigator, deadline));
         Clock.Advance(TimeSpan.FromSeconds(10));
         ((await GetFailureAsync<TessageNotExecutedException>(outcome)).InnerException is TimeoutException).Must().BeTrue();
      }

      [PCT] public Task the_deadline_of_an_asynchronous_call_ends_its_wait_saying_that_it_was_not_executed() =>
         AssertTheDeadlineEndsTheWaitAsync((navigator, deadline) => navigator.GetAsync(new NumberTuery(), deadline: deadline));

      [PCT] public Task the_deadline_of_a_synchronous_call_ends_its_wait_saying_that_it_was_not_executed() =>
         AssertTheDeadlineEndsTheWaitAsync((navigator, deadline) => CallSynchronously(() => navigator.Get(new NumberTuery(), deadline: deadline)));
   }

   public class and_another_endpoint_handles_the_calls_type : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      readonly OtherServerDeclaration _otherServerDeclaration = new();
      BestEffortEndpoint _otherServer = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _otherServer = _otherServerDeclaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment());
         Disposables.Add(_otherServer);
         await _otherServer.StartAsync();
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(Server.Endpoint, typeof(RecordNumberTommand)),
                             new ControlledEndpointDiscovery.Peer(_otherServer, typeof(SecondEndpointOnlyTuery)));
      }

      async Task AssertExecutedByTheNextProcessOfTheEndpointItIsAddressedToAsync(Func<IRemotableTypermediaNavigator, Task<DocumentResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         var next = await StartServerInstanceAsync();
         Discovery.Registry.AnnounceEndpointAddress(ServerDeclaration.Id, next.Endpoint.Address!);
         await ReconcileUntilCompletedAsync(outcome);

         (await outcome).Editor.Must().Be(ServerDeclaration.Name);
         next.Executed.Must().SequenceEqual([nameof(GetDocumentTuery)]);
         _otherServerDeclaration.Executed.Must().Be(0);
      }

      [PCT] public Task an_asynchronous_call_addressed_to_the_stopping_endpoint_waits_for_that_endpoints_next_process() =>
         AssertExecutedByTheNextProcessOfTheEndpointItIsAddressedToAsync(navigator => navigator.GetAsync(new GetDocumentTuery(ServerDeclaration.Id, "a.md")));

      [PCT] public Task a_synchronous_call_addressed_to_the_stopping_endpoint_waits_for_that_endpoints_next_process() =>
         AssertExecutedByTheNextProcessOfTheEndpointItIsAddressedToAsync(navigator => CallSynchronously(() => navigator.Get(new GetDocumentTuery(ServerDeclaration.Id, "a.md"))));

      [PCT] public async Task a_call_addressed_to_the_stopping_endpoint_fails_when_the_timeout_ends_saying_that_the_endpoint_is_not_connected()
      {
         var outcome = await StartWaitingCallAsync(navigator => navigator.GetAsync(new GetDocumentTuery(ServerDeclaration.Id, "a.md")));
         Clock.Advance(HandlerTimeout);
         (await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome)).Message.Must().Contain(ServerDeclaration.Id.ToString()).Contain("which is not connected");
         _otherServerDeclaration.Executed.Must().Be(0);
      }

      ///<summary>While both endpoints were connected, the call waited for one of them to go.</summary>
      [PCT] public async Task a_call_that_had_waited_before_the_stopping_endpoint_rejected_it_waits_only_for_the_rest_of_the_timeout()
      {
         var outcome = Navigator.GetAsync(new NumberTuery());
         Clock.Advance(TimeSpan.FromSeconds(40));
         AssertStillWaiting(outcome);
         Discovery.Registry.RetractEndpointAddress(OtherServerDeclaration.Id, _otherServer.Address!);
         await ReconcileUntilCompletedAsync(AwaitRouteClosedAsync(outcome));
         AssertStillWaiting(outcome);

         Clock.Advance(TimeSpan.FromSeconds(19));
         AssertStillWaiting(outcome);
         Clock.Advance(TimeSpan.FromSeconds(1));
         await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome);
      }
   }

   public class and_the_calling_endpoint_stops : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      async Task AssertStoppingTheCallerEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         var stopping = Caller.StopAsync();
         await GetFailureAsync<EndpointStoppingBeforeExecutionException>(outcome);
         await stopping.WaitAsync(WaitTimeout);
      }

      [PCT] public Task an_asynchronous_call_that_waits_for_the_next_process_fails_with_its_rejection() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task a_synchronous_call_that_waits_for_the_next_process_fails_with_its_rejection() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task the_stop_does_not_wait_for_a_handler_whose_call_waits_for_the_next_process()
      {
         var callToHandler = await StartCallToCallersHandlerAsync();
         AllowCallersHandlerToCallTheServer();
         await AwaitRouteClosedAsync(callToHandler);
         AssertStillWaiting(callToHandler);

         await Caller.StopAsync().WaitAsync(WaitTimeout);
         (await GetFailureAsync<TessageHandlerFailedException>(callToHandler)).Message.Must().Contain(nameof(EndpointStoppingBeforeExecutionException));
      }

      ///<summary>As when a host stops both endpoints.</summary>
      [PCT] public async Task a_handlers_call_that_is_rejected_after_the_stop_has_begun_fails_at_once()
      {
         var callToHandler = await StartCallToCallersHandlerAsync();
         var stopping = Caller.StopAsync();
         AllowCallersHandlerToCallTheServer();

         await stopping.WaitAsync(WaitTimeout);
         (await GetFailureAsync<TessageHandlerFailedException>(callToHandler)).Message.Must().Contain(nameof(EndpointStoppingBeforeExecutionException));
      }
   }
}
