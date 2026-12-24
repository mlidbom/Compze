using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

public abstract partial class When_the_connection_that_carries_a_call_is_lost_before_the_reply_arrives
{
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
   }
}
