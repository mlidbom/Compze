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

///<summary>The Caller discovers the Server through a relay. The relay holds the Server's reply to a call, and loses the Caller's connection rather<br/>
/// than forward the reply. So the Caller can't know whether the Server has executed the call, as when the Server's process is killed.</summary>
public abstract class When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives : ReplacedServerSpecification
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

   ///<summary>Has the relay hold the Server's reply to the next call. Dropping the reply loses the connection.</summary>
   DeliveryRelay.Interruption HoldNextReply() => _relay.Interrupt(DeliveryRelay.Exchange.Other, DeliveryRelay.At.Reply);

   ///<summary>Starts <paramref name="call"/>, and waits until the Server has executed it and the relay holds the reply.</summary>
   async Task<CallAwaitingReply<TResult>> StartUntilReplyIsHeldAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var reply = HoldNextReply();
      var outcome = call(Navigator);
      await reply.Arrived;
      return new CallAwaitingReply<TResult>(outcome, reply);
   }

   ///<summary>Starts <paramref name="call"/>, and once the Server has executed it, loses its connection, and has the Caller reach no process at the<br/>
   /// Server's address any more.</summary>
   async Task<Task<TResult>> StartCallWhoseServerVanishesAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var outcome = (await StartUntilReplyIsHeldAsync(call)).Outcome;
      _relay.Block().EndConnections();
      await AwaitRouteClosedAsync(outcome);
      AssertStillWaiting(outcome);
      return outcome;
   }

   sealed class CallAwaitingReply<TResult>(Task<TResult> outcome, DeliveryRelay.Interruption reply)
   {
      readonly DeliveryRelay.Interruption _reply = reply;
      internal Task<TResult> Outcome { get; } = outcome;
      internal void LoseConnection() => _reply.Drop();
      internal void ForwardReply() => _reply.Forward();
   }

   ///<summary>The Caller's registry clock stands still, so the Caller doesn't ask again who listens at the address.</summary>
   public class while_the_endpoints_process_lives_on : When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
   {
      async Task AssertAskedAgainAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var started = await StartUntilReplyIsHeldAsync(call);
         started.LoseConnection();
         (await started.Outcome.WaitAsync(WaitTimeout)).Value.Must().Be(1);
         Server.Executed.Must().SequenceEqual([nameof(NumberTuery), nameof(NumberTuery)]);
      }

      [PCT] public Task the_same_process_is_asked_an_asynchronous_tuery_again_at_once() => AssertAskedAgainAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task the_same_process_is_asked_a_synchronous_tuery_again_at_once() => AssertAskedAgainAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task the_same_process_is_asked_an_endpoint_addressed_tuery_again_at_once()
      {
         var started = await StartUntilReplyIsHeldAsync(navigator => navigator.GetAsync(new GetDocumentTuery(ServerDeclaration.Id, "a.md")));
         started.LoseConnection();
         (await started.Outcome.WaitAsync(WaitTimeout)).Path.Must().Be("a.md");
         Server.Executed.Must().SequenceEqual([nameof(GetDocumentTuery), nameof(GetDocumentTuery)]);
      }

      async Task AssertNotSentAgainAsync<TResult>(string tommandType, Func<IRemotableTypermediaNavigator, Task<TResult>> call)
      {
         var started = await StartUntilReplyIsHeldAsync(call);
         started.LoseConnection();
         await GetFailureAsync<TessageOutcomeUnknownException>(started.Outcome);
         Server.Executed.Must().SequenceEqual([tommandType]);
      }

      [PCT] public Task an_asynchronous_tommand_with_a_result_is_not_sent_again_and_its_outcome_is_unknown() =>
         AssertNotSentAgainAsync(nameof(RecordNumberTommand), navigator => navigator.PostAsync(RecordNumberTommand.Create(1)));

      [PCT] public Task a_synchronous_tommand_with_a_result_is_not_sent_again_and_its_outcome_is_unknown() =>
         AssertNotSentAgainAsync(nameof(RecordNumberTommand), navigator => CallSynchronously(() => navigator.Post(RecordNumberTommand.Create(1))));

      [PCT] public Task an_asynchronous_tommand_without_a_result_is_not_sent_again_and_its_outcome_is_unknown() =>
         AssertNotSentAgainAsync(nameof(RecordNumberVoidTommand), async navigator =>
         {
            await navigator.PostAsync(RecordNumberVoidTommand.Create(1));
            return "posted";
         });

      [PCT] public Task a_synchronous_tommand_without_a_result_is_not_sent_again_and_its_outcome_is_unknown() =>
         AssertNotSentAgainAsync(nameof(RecordNumberVoidTommand), navigator => CallSynchronously(() =>
         {
            navigator.Post(RecordNumberVoidTommand.Create(1));
            return "posted";
         }));

      async Task AssertAskedOnlyTwiceAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var started = await StartUntilReplyIsHeldAsync(call);
         var secondReply = HoldNextReply();
         started.LoseConnection();
         await secondReply.Arrived;
         secondReply.Drop();
         await GetFailureAsync<TessageOutcomeUnknownException>(started.Outcome);
         Server.Executed.Must().SequenceEqual([nameof(NumberTuery), nameof(NumberTuery)]);
      }

      [PCT] public Task an_asynchronous_tuery_whose_connection_is_lost_a_second_time_is_not_asked_a_third_time_and_its_outcome_is_unknown() =>
         AssertAskedOnlyTwiceAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task a_synchronous_tuery_whose_connection_is_lost_a_second_time_is_not_asked_a_third_time_and_its_outcome_is_unknown() =>
         AssertAskedOnlyTwiceAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task a_navigation_repeats_only_the_tuery_whose_connection_was_lost_and_no_step_before_it()
      {
         var posted = await StartUntilReplyIsHeldAsync(navigator => navigator.NavigateAsync(NavigationSpecification.Post(RecordNumberTommand.Create(1)).Get(_ => new NumberTuery())));
         var tueryReply = HoldNextReply();
         posted.ForwardReply();
         await tueryReply.Arrived;
         tueryReply.Drop();

         await posted.Outcome.WaitAsync(WaitTimeout);
         Server.Executed.Must().SequenceEqual([nameof(RecordNumberTommand), nameof(NumberTuery), nameof(NumberTuery)]);
      }

      [PCT] public async Task a_tuery_whose_handler_fails_when_asked_again_fails_with_the_handlers_failure()
      {
         var started = await StartUntilReplyIsHeldAsync(navigator => navigator.GetAsync(new NumberTuery()));
         Server.FailHandlersWith(new InvalidOperationException("The second execution fails."));
         started.LoseConnection();
         (await GetFailureAsync<TessageHandlerFailedException>(started.Outcome)).Message.Must().Contain("The second execution fails.");
      }
   }

   public class and_the_endpoints_process_is_gone : When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
   {
      async Task AssertAnsweredByTheNextProcessAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartCallWhoseServerVanishesAsync(call);
         var next = await StartServerInstanceAsync();
         await DiscoverNextProcessAsync(next);

         (await outcome.WaitAsync(WaitTimeout)).Value.Must().Be(1);
         Server.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
         next.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      }

      [PCT] public Task the_endpoints_next_process_is_asked_an_asynchronous_tuery_again() => AssertAnsweredByTheNextProcessAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task the_endpoints_next_process_is_asked_a_synchronous_tuery_again() => AssertAnsweredByTheNextProcessAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task a_next_process_that_already_listens_at_the_same_address_is_asked_at_once()
      {
         var started = await StartUntilReplyIsHeldAsync(navigator => navigator.GetAsync(new NumberTuery()));
         var next = await StartServerInstanceAsync();
         _relay.Destination = next.Endpoint.Address!;
         started.LoseConnection();

         await started.Outcome.WaitAsync(WaitTimeout);
         next.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      }

      [PCT] public async Task a_tuery_that_is_rejected_when_asked_again_has_an_unknown_outcome_caused_by_the_rejection()
      {
         var started = await StartUntilReplyIsHeldAsync(navigator => navigator.GetAsync(new GetDocumentTuery(ServerDeclaration.Id, "a.md")));
         var otherServer = new OtherServerDeclaration();
         var otherEndpoint = otherServer.Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment());
         Disposables.Add(otherEndpoint);
         await otherEndpoint.StartAsync();
         _relay.Destination = otherEndpoint.Address!; //It rejects a tuery that is addressed to the Server.
         started.LoseConnection();

         (await GetFailureAsync<TessageOutcomeUnknownException>(started.Outcome)).InnerException.Must().BeAssignableTo<TessageNotExecutedException>();
         otherServer.Executed.Must().Be(0);
      }

      async Task AssertOutcomeIsUnknownWhenTheTimeoutEndsAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartCallWhoseServerVanishesAsync(call);
         Clock.Advance(HandlerTimeout - TimeSpan.FromSeconds(1));
         AssertStillWaiting(outcome);
         Clock.Advance(TimeSpan.FromSeconds(1));

         var failure = await GetFailureAsync<TessageOutcomeUnknownException>(outcome);
         var noHandler = failure.InnerException.Must().BeAssignableTo<NoHandlerForTypermediaTypeException>().Actual;
         noHandler.Message.Must().Contain(ServerDeclaration.Id.ToString()).Contain("known and currently down");
         failure.Message.Must().StartWith($"The connection to {_relay.Address.Uri} was lost").Contain(noHandler.Message);
      }

      [PCT] public Task and_no_next_process_starts_an_asynchronous_tuery_fails_when_the_timeout_ends_saying_first_that_the_connection_was_lost_and_then_that_the_endpoint_is_down() =>
         AssertOutcomeIsUnknownWhenTheTimeoutEndsAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task and_no_next_process_starts_a_synchronous_tuery_fails_when_the_timeout_ends_saying_first_that_the_connection_was_lost_and_then_that_the_endpoint_is_down() =>
         AssertOutcomeIsUnknownWhenTheTimeoutEndsAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task a_tuery_waits_no_longer_than_the_timeout_before_and_after_the_connection_was_lost_together_leaving_out_the_time_the_endpoint_had_it()
      {
         await DiscoverAsync();
         var reply = HoldNextReply();
         var outcome = Navigator.GetAsync(new NumberTuery());
         Clock.Advance(TimeSpan.FromSeconds(40));
         AssertStillWaiting(outcome);
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(Server.Endpoint, typeof(RecordNumberTommand), _relay.Address));
         await reply.Arrived;
         Clock.Advance(TimeSpan.FromSeconds(100));
         _relay.Block().EndConnections();
         await AwaitRouteClosedAsync(outcome);

         Clock.Advance(TimeSpan.FromSeconds(19));
         AssertStillWaiting(outcome);
         Clock.Advance(TimeSpan.FromSeconds(1));
         await GetFailureAsync<TessageOutcomeUnknownException>(outcome);
      }

      async Task AssertCancellingEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, CancellationToken, Task<NumberResource>> call)
      {
         using var caller = new CancellationTokenSource();
         var outcome = await StartCallWhoseServerVanishesAsync(navigator => call(navigator, caller.Token));
         await caller.CancelAsync();
         var cancellation = await GetFailureAsync<RemoteCallCanceledException>(outcome);
         cancellation.MayHaveExecuted.Must().BeTrue();
         cancellation.CancellationToken.Must().Be(caller.Token);
      }

      [PCT] public Task cancelling_an_asynchronous_tuery_ends_its_wait_saying_that_it_may_have_been_executed() =>
         AssertCancellingEndsTheWaitAsync((navigator, cancellationToken) => navigator.GetAsync(new NumberTuery(), cancellationToken));

      [PCT] public Task cancelling_a_synchronous_tuery_ends_its_wait_saying_that_it_may_have_been_executed() =>
         AssertCancellingEndsTheWaitAsync((navigator, cancellationToken) => CallSynchronously(() => navigator.Get(new NumberTuery(), cancellationToken)));

      async Task AssertTheDeadlineEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, RemoteCallDeadline, Task<NumberResource>> call)
      {
         var deadline = RemoteCallDeadline.Seconds(10, Clock);
         var outcome = await StartCallWhoseServerVanishesAsync(navigator => call(navigator, deadline));
         Clock.Advance(TimeSpan.FromSeconds(10));
         (await GetFailureAsync<TessageOutcomeUnknownException>(outcome)).InnerException.Must().BeAssignableTo<TimeoutException>();
      }

      [PCT] public Task the_deadline_of_an_asynchronous_tuery_ends_its_wait_and_its_outcome_is_unknown() =>
         AssertTheDeadlineEndsTheWaitAsync((navigator, deadline) => navigator.GetAsync(new NumberTuery(), deadline: deadline));

      [PCT] public Task the_deadline_of_a_synchronous_tuery_ends_its_wait_and_its_outcome_is_unknown() =>
         AssertTheDeadlineEndsTheWaitAsync((navigator, deadline) => CallSynchronously(() => navigator.Get(new NumberTuery(), deadline: deadline)));

      async Task AssertStoppingTheCallerEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartCallWhoseServerVanishesAsync(call);
         var stopping = Caller.StopAsync();
         await GetFailureAsync<TessageOutcomeUnknownException>(outcome);
         await stopping.WaitAsync(WaitTimeout);
      }

      [PCT] public Task stopping_the_calling_endpoint_ends_the_wait_of_an_asynchronous_tuery_and_its_outcome_is_unknown() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task stopping_the_calling_endpoint_ends_the_wait_of_a_synchronous_tuery_and_its_outcome_is_unknown() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));
   }

   ///<summary>The Server's process lives on, so it would execute a tuery that is asked again.</summary>
   public class and_the_calling_endpoint_is_stopping : When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
   {
      [PCT] public async Task a_tuery_from_a_handler_that_the_stop_waits_for_is_not_asked_again_and_its_outcome_is_unknown()
      {
         var callToHandler = await StartCallToCallersHandlerAsync();
         var reply = HoldNextReply();
         AllowCallersHandlerToCallTheServer();
         await reply.Arrived;
         var stopping = Caller.StopAsync();
         reply.Drop();

         await stopping.WaitAsync(WaitTimeout);
         (await GetFailureAsync<TessageHandlerFailedException>(callToHandler)).Message.Must().Contain(nameof(TessageOutcomeUnknownException));
         Server.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      }

      async Task AssertDisposingTheCallerEndsTheCallAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var started = await StartUntilReplyIsHeldAsync(call);
         var disposing = Caller.DisposeAsync().AsTask();
         await GetFailureAsync<TessageOutcomeUnknownException>(started.Outcome);
         await disposing.WaitAsync(WaitTimeout);
         Server.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      }

      [PCT] public Task an_asynchronous_tuery_whose_connection_the_calling_endpoints_disposal_closes_is_not_asked_again_and_its_outcome_is_unknown() =>
         AssertDisposingTheCallerEndsTheCallAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task a_synchronous_tuery_whose_connection_the_calling_endpoints_disposal_closes_is_not_asked_again_and_its_outcome_is_unknown() =>
         AssertDisposingTheCallerEndsTheCallAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));
   }
}
