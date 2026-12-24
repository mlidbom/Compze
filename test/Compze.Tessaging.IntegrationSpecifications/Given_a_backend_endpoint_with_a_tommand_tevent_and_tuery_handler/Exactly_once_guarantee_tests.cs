using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using System.Transactions;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Internals.TransactionsBX.Testing;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using static Compze.Must.MustActions;
using Compze.UnitOfWork;

namespace Compze.Tessaging.IntegrationSpecifications.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class Exactly_once_guarantee_tests : EndpointHostTestBase
{
   [PCT] public async Task ExactlyOnceTommand_handler_executes_exactly_once()
   {
      await RemoteEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommand());

      await BackendExactlyOnceTommandHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      (await BackendExactlyOnceTommandHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(2, WaitTimeout.Seconds(2)))
                                     .Must()
                                     .Be(false, "handler should execute exactly once");
   }

   [PCT] public async Task ExactlyOnceTevent_remote_handler_executes_exactly_once()
   {
      await Navigator.PostAsync(MyReceivePaymentTommand.Create());

      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      (await MyExactlyOnceTeventRemoteHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(2, WaitTimeout.Seconds(2)))
                                                    .Must()
                                                    .Be(false, "remote tevent handler should execute exactly once");
   }

   [PCT] public async Task ExactlyOnceTommand_handler_executes_exactly_once_even_when_handler_is_slow()
   {
      BackendExactlyOnceTommandHandlerThreadGate.Close();

      await RemoteEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommand());

      await BackendExactlyOnceTommandHandlerThreadGate.AwaitQueueLengthEqualToAsync(1);

      // Wait long enough for the retry poller to have fired multiple times (polling at 500ms, first backoff at 500ms)
      await Task.Delay(2.Seconds());

      BackendExactlyOnceTommandHandlerThreadGate.Open();
      await BackendExactlyOnceTommandHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      (await BackendExactlyOnceTommandHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(2, WaitTimeout.Seconds(2)))
                                     .Must()
                                     .Be(false, "handler should execute exactly once even when slow");
   }

   [PCT] public async Task If_transaction_fails_after_successfully_Sending_ExactlyOnceTommand_tommand_never_reaches_tommand_handler()
   {
      await InvokingAsync(async () => await RemoteEndpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWorkAsync(async unitOfWork =>
                    {
                       Transaction.Current!.FailOnPrepare();
                       await unitOfWork.Resolve<IUnitOfWorkTommandSender>().SendAsync(new MyExactlyOnceTommand());
                    }))
                   .Must().ThrowAsync<TransactionAbortedException>();

      (await BackendExactlyOnceTommandHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(1)))
                                     .Must()
                                     .Be(false, "tommand should not reach handler");
   }

   [PCT] public async Task If_transaction_fails_after_successfully_Publishing_ExactlyOnceTevent_tevent_never_reaches_remote_handler_but_does_reach_local_handler()
   {
      const string exceptionMessage = "82369B6E-80D4-4E64-92B6-A564A7195CC5";
      MyReceivePaymentTommandHandlerThreadGate.SetPostPassThroughAction(_ => Transaction.Current!.FailOnPrepare(new Exception(exceptionMessage)));

      var frontEndException = Invoking(() => Navigator.Post(MyReceivePaymentTommand.Create()))
                                    .Must().Throw<TessageOutcomeUnknownException>().Which;

      frontEndException.Message.Must().Contain(exceptionMessage);

      MyExactlyOnceTeventLocalHandlerThreadGate.Passed.Must().BeGreaterThanOrEqualTo(1);

      (await MyExactlyOnceTeventRemoteHandlerThreadGate.TryAwaitPassedThroughCountEqualToAsync(1, WaitTimeout.Seconds(1)))
                                                    .Must()
                                                    .Be(false, "tevent should not reach handler");
   }
}
