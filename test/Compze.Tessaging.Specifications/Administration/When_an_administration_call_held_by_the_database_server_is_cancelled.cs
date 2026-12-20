using Compze.Contracts;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.SystemBX;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Sql;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration;

///<summary>The caller of the Receiver's administration API (<see cref="IAdministrationNavigator"/>) gives up a call while the<br/>
/// database server holds the call's command. The Receiver's retry policy gives up at once, so the first tommand is marked<br/>
/// failed after its one failed try, and the Receiver then handles the second.</summary>
public class When_an_administration_call_held_by_the_database_server_is_cancelled() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.GiveUpAfter(TimeSpan.Zero))
{
   static readonly TimeSpan Patience = TimeSpan.FromSeconds(15);

   protected override async Task InitializeAsyncInternal()
   {
      Xunit.Assert.SkipUnless(TestEnv.SqlLayer is SqlLayer.MsSql or SqlLayer.PgSql or SqlLayer.MySql, "This specification holds a command on a database server.");
      await StartHostAsync();
   }

   [PCT] public async Task a_cancelled_page_read_ends_while_the_server_still_holds_it_and_a_later_read_lists_the_tessage_marked_failed()
   {
      var mark = await FailTheFirstTommandAsync();
      using var cancellation = new CancellationTokenSource();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(ReceiversDatabase, sql => sql.ContainsOrdinal("@PageSize") && sql.ContainsOrdinal("MarkedFailedUtc")))
      {
         var reading = ReceiversAdministration.ThisEndpoint.GetAsync(EndpointAdministration.FailedTessages, cancellation.Token);
         await blocked.AwaitBlockedAsync(Patience);
         await cancellation.CancelAsync();
         await InvokingAsync(() => reading.WaitAsync(Patience)).Must().ThrowAsync<OperationCanceledException>();
      }
      (await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single().Id.Must().Be(mark.Id);
      await DisposeHostOnceTheReceiverMarkedTheFirstTommandFailedWithTheFailureOfItsOneTryAsync();
   }

   [PCT] public async Task a_cancelled_retry_leaves_the_mark_as_it_was_and_a_later_retry_has_the_tommand_handled_once()
   {
      var mark = await FailTheFirstTommandAsync();
      using var cancellation = new CancellationTokenSource();
      await using(var blocked = await ServerDatabaseCommandBlocker.HoldAsync(ReceiversDatabase, sql => sql.ContainsOrdinal("FailedWrappedTeventTypeId = NULL")))
      {
         var retrying = ReceiversAdministration.ThisEndpoint.PostAsync(mark.Retry._assert().NotNull(), cancellation.Token);
         await blocked.AwaitBlockedAsync(Patience);
         await cancellation.CancelAsync();
         await InvokingAsync(() => retrying.WaitAsync(Patience)).Must().ThrowAsync<OperationCanceledException>();
      }
      var remaining = (await FailedTessagesOfAsync(ReceiversAdministration)).FailedTessages.Single();
      new { remaining.Id, remaining.MarkedFailedAt, remaining.FailedHandlingAttempts }.Must().DeepEqual(new { mark.Id, mark.MarkedFailedAt, FailedHandlingAttempts = 1 });

      await ReceiversAdministration.ThisEndpoint.PostAsync(remaining.Retry._assert().NotNull());
      await HandledGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(15));
      HandledTommandNumbers.Must().SequenceEqual([2, 1]);
      await DisposeHostOnceTheReceiverMarkedTheFirstTommandFailedWithTheFailureOfItsOneTryAsync();
   }

   ///<summary>Awaits the failure the Receiver marked the first tommand failed with, the failure of its one try, and disposes the<br/>
   /// host, which then reports no failure.</summary>
   async Task DisposeHostOnceTheReceiverMarkedTheFirstTommandFailedWithTheFailureOfItsOneTryAsync()
   {
      (await MessageOfTheFailureTheReceiverMarksATommandFailedWithAsync()).Must().Be("Intentional failure of try 1 of tommand 1");
      (await DisposeHostAsync()).Must().BeNull();
   }
}
