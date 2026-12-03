using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Tests.Integration.CQRS;
using Xunit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithEveryThreadPoolThreadHeld;

///<summary>The tevent store holding a user, and the taggregate store over it: each synchronous operation runs while every thread-pool<br/>
/// thread is held (<see cref="EveryThreadPoolThreadHeld"/>). One that finishes needs no pool thread. One that waits for one stalls<br/>
/// whenever the pool is busy, as it is under load.</summary>
///<remarks>On Linux, .NET emulates a synchronous call on a socket that anything has used asynchronously, as an asynchronous unit of<br/>
/// work does the database connection it then returns to the provider's pool. So each operation runs both on connections only<br/>
/// synchronous calls have used and on one an asynchronous unit of work has used.</remarks>
public class The_tevent_store : UniversalTestBase
{
   const string RegisteredEmail = "registered@example.com";
   const string EmailChangedWithThePoolHeld = "changed-with-the-pool-held@example.com";
   const string EmailOfAUserAddedWithThePoolHeld = "added-with-the-pool-held@example.com";

   readonly IDependencyInjectionContainer _container;
   readonly EntityId _userId = EntityId.New();

   protected The_tevent_store()
   {
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             declareTeventStoreTaggregates: store => store.Taggregate<User>());
      _container.ExecuteUnitOfWork(unitOfWork => User.Register(unitOfWork.TaggregateStoreUpdater(), RegisteredEmail, "password", _userId));
   }

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   ///<summary>Runs <paramref name="call"/> with every thread-pool thread held, unless the context skips it: see<br/>
   /// <see cref="SkipWhereTheLinuxSocketRaceCanStallIt"/>.</summary>
   TResult RunWithEveryThreadPoolThreadHeld<TResult>(Func<TResult> call)
   {
      SkipWhereTheLinuxSocketRaceCanStallIt();
      return EveryThreadPoolThreadHeld.Run(call);
   }

   ///<summary>Skips the current specification where <see cref="TheLinuxSocketRace"/> can stall it: where an asynchronous unit of<br/>
   /// work has used the connection, on Linux.</summary>
   protected virtual void SkipWhereTheLinuxSocketRaceCanStallIt() {}

   string EmailOfTheUserASynchronousUnitOfWorkGetsForUpdateAndChanges() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteUnitOfWork(unitOfWork =>
      {
         var user = unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId);
         user.ChangeEmail(EmailChangedWithThePoolHeld);
         return user.Email;
      }));

   string EmailOfAUserASynchronousUnitOfWorkAdds() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteUnitOfWork(unitOfWork =>
         User.Register(unitOfWork.TaggregateStoreUpdater(), EmailOfAUserAddedWithThePoolHeld, "password", EntityId.New()).Email));

   string EmailOfTheUserASynchronousUnitOfWorkGets() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().Get<User>(_userId).Email));

   ///<summary>The types of the tevents in the user's history after a synchronous unit of work deletes it, which the call reads too.</summary>
   IReadOnlyList<string> TeventTypesInTheUsersHistoryAfterASynchronousUnitOfWorkDeletesIt() =>
      RunWithEveryThreadPoolThreadHeld(() =>
      {
         _container.ExecuteUnitOfWork(unitOfWork => unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(_userId).Delete());
         return TeventTypesInTheUsersHistory();
      });

   IReadOnlyList<string> TeventTypesInTheUsersHistoryASynchronousReadReturns() => RunWithEveryThreadPoolThreadHeld(TeventTypesInTheUsersHistory);

   IReadOnlyList<string> TeventTypesInTheUsersHistory() =>
      [.._container.RootResolver.Resolve<ITeventStoreReader>().GetHistory(_userId).Select(it => it.Tevent.GetType().Name)];

   IReadOnlyList<EntityId> TaggregateIdsASynchronousStreamInCreationOrderReturns() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteInIsolatedScope(scope => scope.TeventStore().StreamTaggregateIdsInCreationOrder().ToList()));

   IReadOnlyList<string> TeventTypesASynchronousStreamOfEveryTeventReturns() =>
      RunWithEveryThreadPoolThreadHeld(() => _container.ExecuteInIsolatedScope(scope => scope.TeventStore().ListAllTeventsForTestingPurposesAbsolutelyNotUsableForARealTeventStoreOfAnySize()
                                                                                                    .Select(it => it.Tevent.GetType().Name)
                                                                                                    .ToList()));

   ///<summary>Every call to the database so far was synchronous: the user's registration.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class on_connections_only_synchronous_calls_have_used : The_tevent_store
   {
      [PCT] public void a_synchronous_unit_of_work_gets_the_user_for_update_and_changes_its_email() =>
         EmailOfTheUserASynchronousUnitOfWorkGetsForUpdateAndChanges().Must().Be(EmailChangedWithThePoolHeld);

      [PCT] public void a_synchronous_unit_of_work_adds_a_user() =>
         EmailOfAUserASynchronousUnitOfWorkAdds().Must().Be(EmailOfAUserAddedWithThePoolHeld);

      [PCT] public void a_synchronous_unit_of_work_gets_the_user() =>
         EmailOfTheUserASynchronousUnitOfWorkGets().Must().Be(RegisteredEmail);

      [PCT] public void a_synchronous_unit_of_work_deletes_the_user() =>
         TeventTypesInTheUsersHistoryAfterASynchronousUnitOfWorkDeletesIt().Must().SequenceEqual([nameof(UserRegistered), nameof(UserDeleted)]);

      [PCT] public void a_synchronous_read_of_the_users_history_returns_its_registration() =>
         TeventTypesInTheUsersHistoryASynchronousReadReturns().Must().SequenceEqual([nameof(UserRegistered)]);

      [PCT] public void a_synchronous_stream_of_the_taggregate_ids_in_creation_order_returns_the_users_id() =>
         TaggregateIdsASynchronousStreamInCreationOrderReturns().Must().Contain(_userId);

      [PCT] public void a_synchronous_stream_of_every_tevent_returns_the_users_registration() =>
         TeventTypesASynchronousStreamOfEveryTeventReturns().Must().SequenceEqual([nameof(UserRegistered)]);
   }

   ///<summary>After the user's registration, an asynchronous unit of work got the user for update, reading its history asynchronously<br/>
   /// on the connection of its transaction, and changed its email.</summary>
   [Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
   public class on_a_connection_an_asynchronous_unit_of_work_has_used : The_tevent_store
   {
      const string EmailChangedAsynchronously = "changed-asynchronously@example.com";

      protected override void SkipWhereTheLinuxSocketRaceCanStallIt() => TheLinuxSocketRace.SkipOnLinuxWhenTheDatabaseIsAServer();

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await _container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
            (await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<User>(_userId)).ChangeEmail(EmailChangedAsynchronously));
      }

      [PCT] public void a_synchronous_unit_of_work_gets_the_user_for_update_and_changes_its_email() =>
         EmailOfTheUserASynchronousUnitOfWorkGetsForUpdateAndChanges().Must().Be(EmailChangedWithThePoolHeld);

      [PCT] public void a_synchronous_unit_of_work_adds_a_user() =>
         EmailOfAUserASynchronousUnitOfWorkAdds().Must().Be(EmailOfAUserAddedWithThePoolHeld);

      [PCT] public void a_synchronous_unit_of_work_gets_the_user() =>
         EmailOfTheUserASynchronousUnitOfWorkGets().Must().Be(EmailChangedAsynchronously);

      [PCT] public void a_synchronous_unit_of_work_deletes_the_user() =>
         TeventTypesInTheUsersHistoryAfterASynchronousUnitOfWorkDeletesIt().Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail), nameof(UserDeleted)]);

      [PCT] public void a_synchronous_read_of_the_users_history_returns_its_registration_and_its_email_change() =>
         TeventTypesInTheUsersHistoryASynchronousReadReturns().Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail)]);

      [PCT] public void a_synchronous_stream_of_the_taggregate_ids_in_creation_order_returns_the_users_id() =>
         TaggregateIdsASynchronousStreamInCreationOrderReturns().Must().Contain(_userId);

      [PCT] public void a_synchronous_stream_of_every_tevent_returns_the_users_registration_and_its_email_change() =>
         TeventTypesASynchronousStreamOfEveryTeventReturns().Must().SequenceEqual([nameof(UserRegistered), nameof(UserChangedEmail)]);
   }
}
