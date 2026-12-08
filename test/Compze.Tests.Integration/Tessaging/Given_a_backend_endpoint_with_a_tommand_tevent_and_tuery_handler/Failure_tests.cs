using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Must;

using static Compze.Must.MustActions;
namespace Compze.Tests.Integration.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class Failure_tests : EndpointHostTestBase
{
   [PCT] public async Task If_tommand_handler_with_result_throws_awaiting_SendAsync_throws()
   {
      TommandHandlerWithResultThreadGate.ThrowPostPassThrough(_thrownException);
      await InvokingAsync(async () => await Navigator.PostAsync(MyAtMostOnceTypermediaTommandWithResult.Create()))
                   .Must().ThrowAsync<Exception>();
   }

   [PCT] public async Task If_tommand_handler_with_result_throws_an_exception_that_is_no_deadlock_the_handler_runs_once()
   {
      TommandHandlerWithResultThreadGate.ThrowPostPassThrough(_thrownException);
      await InvokingAsync(async () => await Navigator.PostAsync(MyAtMostOnceTypermediaTommandWithResult.Create()))
           .Must().ThrowAsync<Exception>();
      TommandHandlerWithResultThreadGate.Passed.Must().Be(1);
   }

   [PCT] public void If_tommand_handler_with_result_throws_an_exception_that_is_no_deadlock_the_synchronous_post_runs_the_handler_once()
   {
      TommandHandlerWithResultThreadGate.ThrowPostPassThrough(_thrownException);
      Invoking(() => Navigator.Post(MyAtMostOnceTypermediaTommandWithResult.Create())).Must().Throw<Exception>();
      TommandHandlerWithResultThreadGate.Passed.Must().Be(1);
   }

   [PCT] public async Task If_tuery_handler_throws_awaiting_TueryAsync_throws()
   {
      TueryHandlerThreadGate.ThrowPostPassThrough(_thrownException);
      await InvokingAsync(() => Navigator.GetAsync(new MyTuery()))
           .Must().ThrowAsync<Exception>();
   }

   [PCT] public void If_tuery_handler_throws_Tuery_throws()
   {
      TueryHandlerThreadGate.ThrowPostPassThrough(_thrownException);
      var exception = Invoking(() => Navigator.Get(new MyTuery())).Must().Throw<Exception>().Which;
      exception.Must().NotBeNull();
   }

   readonly IntentionalException _thrownException = new();
   class IntentionalException : Exception;
}
