using Compze.Must;
using Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

public abstract partial class When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
{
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

      [PCT] public async Task a_tuery_from_a_typermedia_client_is_not_asked_again_and_its_outcome_is_unknown()
      {
         await using var client = await MatrixTypermediaClient.ConnectToAsync(_relay.Address, registrar => registrar.RequireTessagingSpecificationTypeMappings());
         await AssertNotSentAgainAsync(nameof(NumberTuery), _ => client.Navigator.GetAsync(new NumberTuery()));
      }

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
}
