using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.StoppingEndpoints;

///<summary>The Caller has discovered the Server, whose stop has begun and goes on until the specification ends, so the Server rejects each of<br/>
/// the Caller's calls. The Caller's clock stands still unless a fact advances it, so no wait of the Caller's ends by itself.</summary>
public abstract class When_an_endpoint_that_is_stopping_rejects_a_call : UniversalTestBase
{
   static readonly TimeSpan WaitTimeout = TimeSpan.FromSeconds(30);

   readonly FakeTimeProvider _clock = new();
   readonly FakeTimeProvider _registryClock = new();
   readonly ControlledEndpointDiscovery _discovery;
   readonly CallerDeclaration _callerDeclaration;
   readonly BestEffortEndpoint _caller;
   readonly List<IAsyncDisposable> _disposables = [];
   ServerInstance _server = null!;

   protected When_an_endpoint_that_is_stopping_rejects_a_call()
   {
      _discovery = new ControlledEndpointDiscovery(_registryClock);
      _callerDeclaration = new CallerDeclaration(_clock);
      _caller = _callerDeclaration.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment(_discovery));
   }

   IRemotableTypermediaNavigator Navigator => _caller.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();

   ///<summary>Where the Caller discovers <paramref name="server"/>.</summary>
   protected virtual Task<EndpointAddress> GetDiscoveredAddressAsync(BestEffortEndpoint server) => Task.FromResult(server.Address!);

   protected override async Task InitializeAsyncInternal()
   {
      await _caller.StartAsync();
      _server = await StartServerInstanceAsync();
      await DiscoverAsync(new ControlledEndpointDiscovery.Peer(_server.Endpoint, typeof(NumberTuery), await GetDiscoveredAddressAsync(_server.Endpoint)));
      await _server.BeginStopAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      _callerDeclaration.ServerCallAllowed.TrySetResult();
      _clock.Advance(TimeSpan.FromDays(1)); //Disposing the Caller would wait for a call that a failed fact left waiting for the clock.
      await _caller.DisposeAsync();
      foreach(var disposable in _disposables) await disposable.DisposeAsync();
      _discovery.Dispose();
   }

   async Task<ServerInstance> StartServerInstanceAsync()
   {
      var instance = await ServerInstance.StartAsync();
      _disposables.Add(instance);
      return instance;
   }

   Task DiscoverAsync(params ControlledEndpointDiscovery.Peer[] peers) => ReconcileUntilCompletedAsync(_discovery.DiscoverAsync(_caller, peers));

   ///<summary>Has the Caller reconcile its connections with its registry, as it does every second, until <paramref name="task"/> has completed.</summary>
   async Task ReconcileUntilCompletedAsync(Task task)
   {
      using var timeout = new CancellationTokenSource(WaitTimeout);
      while(!task.IsCompleted)
      {
         _registryClock.Advance(TimeSpan.FromSeconds(1));
         await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
      }
      await task;
   }

   async Task<ExternalCall> StartExternalCallToCallerAsync()
   {
      var call = await ExternalCall.StartAsync(_caller, navigator => navigator.GetAsync(new AddTuery()));
      _disposables.Add(call);
      return call;
   }

   ///<summary>Starts <paramref name="call"/>, waits until the Server has rejected it, and asserts that it goes on. No route leads to the Server<br/>
   /// any more once it has rejected a call.</summary>
   async Task<Task<TResult>> StartRejectedCallAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var outcome = call(Navigator);
      await AwaitRejectionAsync(outcome);
      return outcome;
   }

   async Task AwaitRejectionAsync(Task call)
   {
      using var timeout = new CancellationTokenSource(WaitTimeout);
      while(!call.IsCompleted && await ControlledEndpointDiscovery.HasRouteAsync(_caller, typeof(RecordNumberTommand), timeout.Token)) await Task.Yield();
      AssertStillWaiting(call);
   }

   static void AssertStillWaiting(Task call) => (call.IsCompleted ? $"The call ended: {call.Exception?.InnerException}" : "waiting").Must().Be("waiting");

   static Task<TResult> CallSynchronously<TResult>(Func<TResult> call) => Task.Run(call);

   static async Task<TException> GetFailureAsync<TException>(Task call) where TException : Exception =>
      (await InvokingAsync(() => call.WaitAsync(WaitTimeout)).Must().ThrowAsync<TException>()).Which;

   public class and_the_endpoints_next_process_starts : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      ///<summary>The next process starts only once the Server has rejected the call.</summary>
      async Task AssertExecutedOnceByTheNextProcessAsync<TResult>(string tessageType, Func<IRemotableTypermediaNavigator, Task<TResult>> call)
      {
         var outcome = await StartRejectedCallAsync(call);
         var next = await StartServerInstanceAsync();
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(next.Endpoint, typeof(NumberTuery)));

         await outcome.WaitAsync(WaitTimeout);
         next.Executed.Must().SequenceEqual([tessageType]);
         _server.Executed.Must().BeEmpty();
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
         var outcome = await StartRejectedCallAsync(call);
         var next = await StartServerInstanceAsync();
         _relay.Destination = next.Endpoint.Address!;
         //The Caller asks again who listens at the address. That ends its connection through the relay to the stopping process.
         _relay.Interrupt(DeliveryRelay.Exchange.Advertisement, DeliveryRelay.At.Request).Drop();
         await ReconcileUntilCompletedAsync(outcome);

         next.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
         _server.Executed.Must().BeEmpty();
      }

      [PCT] public Task it_executes_an_asynchronous_tuery_once() => AssertExecutedOnceByTheNextProcessAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task it_executes_a_synchronous_tuery_once() => AssertExecutedOnceByTheNextProcessAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));
   }

   public class and_no_next_process_of_the_endpoint_starts : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      async Task AssertFailsWhenTheTimeoutEndsAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartRejectedCallAsync(call);
         _clock.Advance(CallerDeclaration.HandlerTimeout - TimeSpan.FromSeconds(1));
         AssertStillWaiting(outcome);
         _clock.Advance(TimeSpan.FromSeconds(1));
         (await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome)).Message.Must().Contain(ServerDeclaration.Id.ToString())
                                                                              .Contain("known and currently down");
         _server.Executed.Must().BeEmpty();
      }

      [PCT] public Task an_asynchronous_call_fails_when_the_handler_availability_timeout_ends_saying_that_the_endpoint_is_down() =>
         AssertFailsWhenTheTimeoutEndsAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task a_synchronous_call_fails_when_the_handler_availability_timeout_ends_saying_that_the_endpoint_is_down() =>
         AssertFailsWhenTheTimeoutEndsAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      async Task AssertCancellingEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, CancellationToken, Task<NumberResource>> call)
      {
         using var caller = new CancellationTokenSource();
         var outcome = await StartRejectedCallAsync(navigator => call(navigator, caller.Token));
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
         var deadline = RemoteCallDeadline.Seconds(10, _clock);
         var outcome = await StartRejectedCallAsync(navigator => call(navigator, deadline));
         _clock.Advance(TimeSpan.FromSeconds(10));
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
         _disposables.Add(_otherServer);
         await _otherServer.StartAsync();
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(_server.Endpoint, typeof(RecordNumberTommand)),
                             new ControlledEndpointDiscovery.Peer(_otherServer, typeof(SecondEndpointOnlyTuery)));
      }

      async Task AssertExecutedByTheNextProcessOfTheEndpointItIsAddressedToAsync(Func<IRemotableTypermediaNavigator, Task<DocumentResource>> call)
      {
         var outcome = await StartRejectedCallAsync(call);
         var next = await StartServerInstanceAsync();
         _discovery.Registry.AnnounceEndpointAddress(ServerDeclaration.Id, next.Endpoint.Address!);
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
         var outcome = await StartRejectedCallAsync(navigator => navigator.GetAsync(new GetDocumentTuery(ServerDeclaration.Id, "a.md")));
         _clock.Advance(CallerDeclaration.HandlerTimeout);
         (await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome)).Message.Must().Contain(ServerDeclaration.Id.ToString()).Contain("which is not connected");
         _otherServerDeclaration.Executed.Must().Be(0);
      }

      ///<summary>While both endpoints were connected, the call waited for one of them to go.</summary>
      [PCT] public async Task a_call_that_had_waited_before_the_stopping_endpoint_rejected_it_waits_only_for_the_rest_of_the_timeout()
      {
         var outcome = Navigator.GetAsync(new NumberTuery());
         _clock.Advance(TimeSpan.FromSeconds(40));
         AssertStillWaiting(outcome);
         _discovery.Registry.RetractEndpointAddress(OtherServerDeclaration.Id, _otherServer.Address!);
         await ReconcileUntilCompletedAsync(AwaitRejectionAsync(outcome));

         _clock.Advance(TimeSpan.FromSeconds(19));
         AssertStillWaiting(outcome);
         _clock.Advance(TimeSpan.FromSeconds(1));
         await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome);
      }
   }

   public class and_the_calling_endpoint_stops : When_an_endpoint_that_is_stopping_rejects_a_call
   {
      async Task AssertStoppingTheCallerEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartRejectedCallAsync(call);
         var stopping = _caller.StopAsync();
         await GetFailureAsync<EndpointStoppingBeforeExecutionException>(outcome);
         await stopping.WaitAsync(WaitTimeout);
      }

      [PCT] public Task an_asynchronous_call_that_waits_for_the_next_process_fails_with_its_rejection() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task a_synchronous_call_that_waits_for_the_next_process_fails_with_its_rejection() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task the_stop_does_not_wait_for_a_handler_whose_call_waits_for_the_next_process()
      {
         _callerDeclaration.ServerCallAllowed.TrySetResult();
         var externalCall = await StartExternalCallToCallerAsync();
         await AwaitRejectionAsync(externalCall.Outcome);

         await _caller.StopAsync().WaitAsync(WaitTimeout);
         (await GetFailureAsync<TessageHandlerFailedException>(externalCall.Outcome)).Message.Must().Contain(nameof(EndpointStoppingBeforeExecutionException));
      }

      ///<summary>As when a host stops both endpoints.</summary>
      [PCT] public async Task a_handlers_call_that_is_rejected_after_the_stop_has_begun_fails_at_once()
      {
         var externalCall = await StartExternalCallToCallerAsync();
         await _callerDeclaration.HandlerBegun.Task.WaitAsync(WaitTimeout);
         var stopping = _caller.StopAsync();
         _callerDeclaration.ServerCallAllowed.TrySetResult();

         await stopping.WaitAsync(WaitTimeout);
         (await GetFailureAsync<TessageHandlerFailedException>(externalCall.Outcome)).Message.Must().Contain(nameof(EndpointStoppingBeforeExecutionException));
      }
   }
}
