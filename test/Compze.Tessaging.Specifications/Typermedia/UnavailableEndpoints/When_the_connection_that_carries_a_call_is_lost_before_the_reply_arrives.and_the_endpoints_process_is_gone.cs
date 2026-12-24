using Compze.Must;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

public abstract partial class When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
{
   public class and_the_endpoints_process_is_gone : When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
   {
      async Task AssertAnsweredByTheNextProcessAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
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

      [PCT] public async Task a_tuery_that_another_endpoint_at_the_same_address_rejects_when_it_is_asked_again_has_an_unknown_outcome_caused_by_the_rejection()
      {
         var started = await StartUntilReplyIsHeldAsync(navigator => navigator.GetAsync(new GetDocumentTuery(ServerDeclaration.Id, "a.md")));
         var otherServer = new OtherServerDeclaration();
         _relay.Destination = (await StartOtherServerAsync(otherServer)).Address!;
         started.LoseConnection();

         (await GetFailureAsync<TessageOutcomeUnknownException>(started.Outcome)).InnerException.Must().BeAssignableTo<TessageNotExecutedException>();
         otherServer.Executed.Must().Be(0);
      }

      async Task AssertOutcomeIsUnknownWhenTheTimeoutEndsAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         await AdvanceToEndOfTimeoutAsync(outcome, remaining: HandlerTimeout);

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
         await Clock.AwaitTimedWaitAsync(HandlerTimeout);
         Clock.Advance(TimeSpan.FromSeconds(40));
         AssertStillWaiting(outcome);
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(Server.Endpoint, typeof(RecordNumberTommand), _relay.Address));
         await reply.Arrived;
         Clock.Advance(TimeSpan.FromSeconds(100));
         _relay.Block().EndConnections();
         await AwaitRouteClosedAsync(outcome);

         await AdvanceToEndOfTimeoutAsync(outcome, remaining: TimeSpan.FromSeconds(20));
         await GetFailureAsync<TessageOutcomeUnknownException>(outcome);
      }

      async Task AssertCancellingEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, CancellationToken, Task<NumberResource>> call)
      {
         using var caller = new CancellationTokenSource();
         var outcome = await StartWaitingCallAsync(navigator => call(navigator, caller.Token));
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
         var outcome = await StartWaitingCallAsync(navigator => call(navigator, deadline));
         Clock.Advance(TimeSpan.FromSeconds(10));
         (await GetFailureAsync<TessageOutcomeUnknownException>(outcome)).InnerException.Must().BeAssignableTo<TimeoutException>();
      }

      [PCT] public Task the_deadline_of_an_asynchronous_tuery_ends_its_wait_and_its_outcome_is_unknown() =>
         AssertTheDeadlineEndsTheWaitAsync((navigator, deadline) => navigator.GetAsync(new NumberTuery(), deadline: deadline));

      [PCT] public Task the_deadline_of_a_synchronous_tuery_ends_its_wait_and_its_outcome_is_unknown() =>
         AssertTheDeadlineEndsTheWaitAsync((navigator, deadline) => CallSynchronously(() => navigator.Get(new NumberTuery(), deadline: deadline)));

      async Task AssertStoppingTheCallerEndsTheWaitAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         var stopping = Caller.StopAsync();
         await GetFailureAsync<TessageOutcomeUnknownException>(outcome);
         await stopping.WaitAsync(WaitTimeout);
      }

      [PCT] public Task stopping_the_calling_endpoint_ends_the_wait_of_an_asynchronous_tuery_and_its_outcome_is_unknown() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task stopping_the_calling_endpoint_ends_the_wait_of_a_synchronous_tuery_and_its_outcome_is_unknown() =>
         AssertStoppingTheCallerEndsTheWaitAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));
   }
}
