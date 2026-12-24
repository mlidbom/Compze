using Compze.DependencyInjection;
using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Must;
using Compze.Tessaging.TessageBus;

namespace Compze.Tessaging.IntegrationSpecifications.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public class Transaction_policies : EndpointHostTestBase
{
   [PCT] public async Task Tommand_handler_runs_in_transaction_with_isolation_level_ReadCommitted()
   {
      await RemoteEndpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommand());

      await BackendExactlyOnceTommandHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      var transaction = BackendExactlyOnceTommandHandlerThreadGate.PassedThrough.Single().Transaction;
      transaction.Must().NotBeNull()
                 .Actual.IsolationLevel
                 .Must().Be(IsolationLevel.ReadCommitted);
   }

   [PCT] public async Task Tommand_handler_with_result_runs_in_transaction_with_isolation_level_ReadCommitted()
   {
      var tommandResult = await Navigator.PostAsync(MyAtMostOnceTypermediaTommandWithResult.Create());

      tommandResult.Must().NotBeNull();

      await TommandHandlerWithResultThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      var transaction = TommandHandlerWithResultThreadGate.PassedThrough.Single().Transaction._assert().NotNull();
      transaction.Must().NotBeNull()
                 .Actual.IsolationLevel
                 .Must().Be(IsolationLevel.ReadCommitted);
   }

   [PCT] public async Task Tevent_handler_runs_in_transaction_with_isolation_level_ReadCommitted()
   {
      await Navigator.PostAsync(MyReceivePaymentTommand.Create());

      await MyExactlyOnceTeventRemoteHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      var transaction = MyExactlyOnceTeventRemoteHandlerThreadGate.PassedThrough.Single().Transaction;
      transaction.Must().NotBeNull()
                 .Actual.IsolationLevel
                 .Must().Be(IsolationLevel.ReadCommitted);
   }

   [PCT] public async Task Tuery_handler_does_not_run_in_transaction()
   {
      await Navigator.GetAsync(new MyTuery());

      await TueryHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1);
      TueryHandlerThreadGate.PassedThrough.Single().Transaction.Must().BeNull();
   }
}
