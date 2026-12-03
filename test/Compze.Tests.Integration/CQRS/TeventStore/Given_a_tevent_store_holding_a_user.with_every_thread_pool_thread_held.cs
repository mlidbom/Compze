using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>The tevent store's synchronous reads and saves, and the taggregate store's synchronous gets and saves over it, each run while<br/>
/// every thread-pool thread is held (<see cref="EveryThreadPoolThreadHeld"/>): a call that finishes needs no pool thread. One that<br/>
/// waits for one stalls whenever the pool is busy, as it is under load.</summary>
///<remarks>On Linux, .NET completes a synchronous read or write of a socket on a pool thread once anything has used the socket<br/>
/// asynchronously, as an asynchronous unit of work does with the database connection it then returns to the provider's pool. Windows<br/>
/// blocks such a call for real. So each call runs both on connections only synchronous calls have used and on one an asynchronous<br/>
/// unit of work has used.</remarks>
public partial class Given_a_tevent_store_holding_a_user
{
   const string EmailChangedWhileEveryThreadPoolThreadIsHeld = "changed-while-every-thread-pool-thread-is-held@example.com";
   const string EmailOfAUserAddedWhileEveryThreadPoolThreadIsHeld = "added-while-every-thread-pool-thread-is-held@example.com";

   string EmailOfTheUserASynchronousUnitOfWorkGetsForUpdateAndChanges() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteUnitOfWork(unitOfWork =>
      {
         var user = unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId);
         user.ChangeEmail(EmailChangedWhileEveryThreadPoolThreadIsHeld);
         return user.Email;
      }));

   string EmailOfAUserASynchronousUnitOfWorkAdds() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteUnitOfWork(unitOfWork =>
         User.Register(unitOfWork.TaggregateStoreUpdater(), EmailOfAUserAddedWhileEveryThreadPoolThreadIsHeld, "password", EntityId.New()).Email));

   string EmailOfTheUserASynchronousUnitOfWorkGets() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().Get<User>(_userId).Email));

   IReadOnlyList<string> TeventTypesInTheUsersHistoryASynchronousReadReturns() =>
      EveryThreadPoolThreadHeld.Run(() => _container.RootResolver.Resolve<ITeventStoreReader>().GetHistory(_userId).Select(it => it.Tevent.GetType().Name).ToList());

   IReadOnlyList<EntityId> TaggregateIdsASynchronousStreamInCreationOrderReturns() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteInIsolatedScope(scope => scope.TeventStore().StreamTaggregateIdsInCreationOrder().ToList()));

   IReadOnlyList<string> TeventTypesASynchronousStreamOfEveryTeventReturns() =>
      EveryThreadPoolThreadHeld.Run(() => _container.ExecuteInIsolatedScope(scope => scope.TeventStore().ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                                                    .Select(it => it.Tevent.GetType().Name)
                                                                                                    .ToList()));

   ///<summary>The types of the tevents in the user's history after a synchronous unit of work deletes it, which the call reads too.</summary>
   IReadOnlyList<string> TeventTypesInTheUsersHistoryAfterASynchronousUnitOfWorkDeletesIt() =>
      EveryThreadPoolThreadHeld.Run(() =>
      {
         _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId).Delete());
         return _container.RootResolver.Resolve<ITeventStoreReader>().GetHistory(_userId).Select(it => it.Tevent.GetType().Name).ToList();
      });

   ///<summary>Every call to the database so far was synchronous: the user's registration.</summary>
   public class whose_database_connections_only_synchronous_calls_have_used : Given_a_tevent_store_holding_a_user
   {
      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : whose_database_connections_only_synchronous_calls_have_used
      {
         [PCT] public void a_synchronous_unit_of_work_gets_the_user_for_update_and_changes_its_email() =>
            EmailOfTheUserASynchronousUnitOfWorkGetsForUpdateAndChanges().Must().Be(EmailChangedWhileEveryThreadPoolThreadIsHeld);

         [PCT] public void a_synchronous_unit_of_work_adds_a_new_user() =>
            EmailOfAUserASynchronousUnitOfWorkAdds().Must().Be(EmailOfAUserAddedWhileEveryThreadPoolThreadIsHeld);

         [PCT] public void a_synchronous_unit_of_work_gets_the_user() =>
            EmailOfTheUserASynchronousUnitOfWorkGets().Must().Be("registered@example.com");

         [PCT] public void a_synchronous_read_of_the_users_history_returns_its_registration() =>
            TeventTypesInTheUsersHistoryASynchronousReadReturns().Must().Contain(nameof(UserRegistered));

         [PCT] public void a_synchronous_stream_of_the_taggregate_ids_in_creation_order_returns_the_users_id() =>
            TaggregateIdsASynchronousStreamInCreationOrderReturns().Must().Contain(_userId);

         [PCT] public void a_synchronous_stream_of_every_tevent_returns_the_users_registration() =>
            TeventTypesASynchronousStreamOfEveryTeventReturns().Must().Contain(nameof(UserRegistered));

         [PCT] public void a_synchronous_unit_of_work_deletes_the_user() =>
            TeventTypesInTheUsersHistoryAfterASynchronousUnitOfWorkDeletesIt().Must().SequenceEqual([nameof(UserRegistered), nameof(UserDeleted)]);
      }
   }

   ///<summary>After the user's registration, an asynchronous unit of work got the user for update, reading its history asynchronously<br/>
   /// on the connection of its transaction, and changed its email.</summary>
   public class whose_database_connection_an_asynchronous_unit_of_work_has_used : Given_a_tevent_store_holding_a_user
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
            (await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<User>(_userId)).ChangeEmail("changed-asynchronously@example.com"));
      }

      [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
      public class while_every_thread_pool_thread_is_held : whose_database_connection_an_asynchronous_unit_of_work_has_used
      {
         [PCT] public void a_synchronous_unit_of_work_gets_the_user_for_update_and_changes_its_email() =>
            EmailOfTheUserASynchronousUnitOfWorkGetsForUpdateAndChanges().Must().Be(EmailChangedWhileEveryThreadPoolThreadIsHeld);

         [PCT] public void a_synchronous_unit_of_work_adds_a_new_user() =>
            EmailOfAUserASynchronousUnitOfWorkAdds().Must().Be(EmailOfAUserAddedWhileEveryThreadPoolThreadIsHeld);

         [PCT] public void a_synchronous_unit_of_work_gets_the_user() =>
            EmailOfTheUserASynchronousUnitOfWorkGets().Must().Be("changed-asynchronously@example.com");

         [PCT] public void a_synchronous_read_of_the_users_history_returns_its_registration_and_its_email_change() =>
            TeventTypesInTheUsersHistoryASynchronousReadReturns().Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail)]);

         [PCT] public void a_synchronous_stream_of_the_taggregate_ids_in_creation_order_returns_the_users_id() =>
            TaggregateIdsASynchronousStreamInCreationOrderReturns().Must().Contain(_userId);

         [PCT] public void a_synchronous_stream_of_every_tevent_returns_the_users_registration_and_its_email_change() =>
            TeventTypesASynchronousStreamOfEveryTeventReturns().Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail)]);

         [PCT] public void a_synchronous_unit_of_work_deletes_the_user() =>
            TeventTypesInTheUsersHistoryAfterASynchronousUnitOfWorkDeletesIt().Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail), nameof(UserDeleted)]);
      }
   }
}
