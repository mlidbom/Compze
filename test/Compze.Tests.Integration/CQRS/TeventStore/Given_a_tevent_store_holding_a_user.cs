using Compze.Threading.Tasks;
using System.Transactions;
using Compze.Abstractions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore;
using Compze.Teventive.TeventStore.Abstractions;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>A tevent store holding a user.</summary>
public class Given_a_tevent_store_holding_a_user : UniversalTestBase
{
   ///<summary>How many units of work at once get the user for update below: more than the database provider's connection pool has<br/>
   /// connections, on a test database pool that gives the database one pooled connection (<see cref="OnOnePooledConnection"/>).</summary>
   ///<remarks>A unit of work holds a connection of the pool, its transaction's, until it completes, and the others wait for it, some for the<br/>
   /// user's lock too. So each completes only if it needs no connection but its transaction's.<br/>
   /// Twenty, not more: the units of work get a connection one at a time, and those queued for one behind them time out after the<br/>
   /// provider's connection timeout, fifteen seconds by default.</remarks>
   const int UnitsOfWork = 20;

   readonly IDependencyInjectionContainer _container;
   readonly EntityId _userId = EntityId.New();

   protected Given_a_tevent_store_holding_a_user() : this(selectTheDbPool: null) {}

   ///<summary>The tevent store, on the test database pool <paramref name="selectTheDbPool"/> selects, or the current test's default when it's null.</summary>
   protected Given_a_tevent_store_holding_a_user(Action<IComponentRegistrar>? selectTheDbPool)
   {
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new User(dependencies)),
                                                             selectTheDbPool: selectTheDbPool);
      InUnitOfWork(taggregates => User.Register(taggregates, "registered@example.com", "password", _userId));
   }

   ///<summary>Selects a test database pool that gives the database one pooled connection: see <see cref="UnitsOfWork"/>.</summary>
   static void OnOnePooledConnection(IComponentRegistrar registrar) => registrar.CurrentTestsDbPoolWithOneConnectionPerDatabase();

   protected override async Task DisposeAsyncInternal() => await _container.StopTheEngineAndDisposeAsync();

   void InUnitOfWork(Action<ITaggregateStoreUpdater> work) => _container.ExecuteUnitOfWork(unitOfWork => work(unitOfWork.TaggregateStoreUpdater()));

   int EmailChangesInTheUsersHistory => _container.RootResolver.Resolve<ITeventStoreReader>().GetHistory(_userId).Count(it => it.Tevent is IUserTevent.ChangedEmail);

   ///<summary>Each of <see cref="UnitsOfWork"/> units of work, on a thread of its own, gets the user for update and changes its email. A thread<br/>
   /// of its own, as each waits for the user's lock blocking its thread: on thread-pool threads, they would starve the pool.</summary>
   async Task EachGetTheUserForUpdateAndChangeItsEmailAtOnce() =>
      await Task.WhenAll(Enumerable.Range(0, UnitsOfWork)
                                   .Select(number => Task.RunOnDedicatedThreadAsync(
                                              () => InUnitOfWork(taggregates => taggregates.GetForUpdate<User>(_userId).ChangeEmail($"user{number}@example.com")))));

   ///<summary>Each of <see cref="UnitsOfWork"/> units of work, started on a thread-pool thread, as an ASP.NET Core route's is, gets the user for<br/>
   /// update asynchronously, awaits while it holds it, and changes its email.</summary>
   async Task EachGetTheUserForUpdateAsynchronouslyAndChangeItsEmailAfterAnAwaitAtOnce() =>
      await Task.WhenAll(Enumerable.Range(0, UnitsOfWork)
                                   .Select(number => Task.Run(() => _container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
                                    {
                                       var user = await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<User>(_userId);
                                       await Task.Yield();
                                       user.ChangeEmail($"user{number}@example.com");
                                    }))));

   ///<summary>The user's email has never changed, so the first unit of work below to change it stores a type of tevent the store hasn't<br/>
   /// stored before.</summary>
   public class whose_email_has_never_changed : Given_a_tevent_store_holding_a_user
   {
      protected whose_email_has_never_changed() : base(OnOnePooledConnection) {}

      public class and_more_units_of_work_at_once_than_the_connection_pool_has_connections_each_get_it_for_update_and_change_its_email : whose_email_has_never_changed
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await EachGetTheUserForUpdateAndChangeItsEmailAtOnce();
         }

         [PCT] public void the_users_history_has_an_email_change_from_each_unit_of_work() => EmailChangesInTheUsersHistory.Must().Be(UnitsOfWork);
      }

      public class and_more_units_of_work_at_once_than_the_connection_pool_has_connections_each_get_it_for_update_asynchronously_and_change_its_email_after_an_await : whose_email_has_never_changed
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await EachGetTheUserForUpdateAsynchronouslyAndChangeItsEmailAfterAnAwaitAtOnce();
         }

         [PCT] public void the_users_history_has_an_email_change_from_each_unit_of_work() => EmailChangesInTheUsersHistory.Must().Be(UnitsOfWork);
      }
   }

   ///<summary>The user's email has changed once, so the units of work below store no type of tevent that the store hasn't stored before.</summary>
   public class whose_email_a_unit_of_work_has_changed : Given_a_tevent_store_holding_a_user
   {
      protected whose_email_a_unit_of_work_has_changed() : base(OnOnePooledConnection) => InUnitOfWork(taggregates => taggregates.GetForUpdate<User>(_userId).ChangeEmail("changed@example.com"));

      public class and_more_units_of_work_at_once_than_the_connection_pool_has_connections_each_get_it_for_update_and_change_its_email : whose_email_a_unit_of_work_has_changed
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await EachGetTheUserForUpdateAndChangeItsEmailAtOnce();
         }

         [PCT] public void the_users_history_has_an_email_change_from_each_unit_of_work_and_the_first_change() => EmailChangesInTheUsersHistory.Must().Be(UnitsOfWork + 1);
      }

      public class and_more_units_of_work_at_once_than_the_connection_pool_has_connections_each_get_it_for_update_asynchronously_and_change_its_email_after_an_await : whose_email_a_unit_of_work_has_changed
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            await EachGetTheUserForUpdateAsynchronouslyAndChangeItsEmailAfterAnAwaitAtOnce();
         }

         [PCT] public void the_users_history_has_an_email_change_from_each_unit_of_work_and_the_first_change() => EmailChangesInTheUsersHistory.Must().Be(UnitsOfWork + 1);
      }
   }

   public class when_a_unit_of_work_gets_it_for_update_and_the_tevent_cache_is_cleared_before_the_unit_of_work_changes_its_email : Given_a_tevent_store_holding_a_user
   {
      public when_a_unit_of_work_gets_it_for_update_and_the_tevent_cache_is_cleared_before_the_unit_of_work_changes_its_email() => InUnitOfWork(taggregates =>
      {
         var user = taggregates.GetForUpdate<User>(_userId);
         _container.RootResolver.Resolve<ITeventCache>().Clear();
         user.ChangeEmail("changed@example.com");
      });

      [PCT] public void the_users_history_has_the_email_change() => EmailChangesInTheUsersHistory.Must().Be(1);
   }

   ///<summary>A unit of work, on a thread of its own, changes the user's email, and is held after its transaction has committed, before it<br/>
   /// completes, until <see cref="LetTheHeldUnitOfWorkComplete"/>: as when the thread completing a transaction is descheduled after the<br/>
   /// database has committed it and released the user's lock, before the transaction's completion handlers run.</summary>
   ///<remarks>It's held in a handler of <see cref="Transaction.TransactionCompleted"/> that it subscribes before it gets the user for update,<br/>
   /// so before any the tevent store subscribes: the handlers run in the order they were subscribed.</remarks>
   public class when_a_unit_of_work_that_changes_its_email_is_held_between_its_commit_and_its_completion : Given_a_tevent_store_holding_a_user
   {
      readonly IThreadGate _completionOfTheHeldUnitOfWork = IThreadGate.NewClosed(WaitTimeout.Seconds(10));
      Task _heldUnitOfWork = Task.CompletedTask;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _heldUnitOfWork = Task.RunOnDedicatedThreadAsync(() => InUnitOfWork(taggregates =>
         {
            Transaction.Current._assert().NotNull().TransactionCompleted += (_, _) => _completionOfTheHeldUnitOfWork.AwaitPassThrough();
            taggregates.GetForUpdate<User>(_userId).ChangeEmail("held@example.com");
         }));
         await _completionOfTheHeldUnitOfWork.AwaitQueueLengthEqualToAsync(1);
      }

      async Task LetTheHeldUnitOfWorkComplete()
      {
         _completionOfTheHeldUnitOfWork.Open();
         await _heldUnitOfWork;
      }

      protected override async Task DisposeAsyncInternal()
      {
         await LetTheHeldUnitOfWorkComplete();
         await base.DisposeAsyncInternal();
      }

      public class and_another_unit_of_work_changes_its_email_meanwhile : when_a_unit_of_work_that_changes_its_email_is_held_between_its_commit_and_its_completion
      {
         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            InUnitOfWork(taggregates => taggregates.GetForUpdate<User>(_userId).ChangeEmail("meanwhile@example.com"));
         }

         public class and_the_held_unit_of_work_then_completes : and_another_unit_of_work_changes_its_email_meanwhile
         {
            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await LetTheHeldUnitOfWorkComplete();
            }

            [PCT] public void a_read_of_the_users_history_finds_both_email_changes() => EmailChangesInTheUsersHistory.Must().Be(2);
         }

         public class and_a_third_unit_of_work_gets_it_for_update_before_the_held_unit_of_work_completes_and_changes_its_email_after : and_another_unit_of_work_changes_its_email_meanwhile
         {
            protected override async Task InitializeAsyncInternal()
            {
               await base.InitializeAsyncInternal();
               await _container.ScopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
               {
                  var user = await unitOfWork.TaggregateStoreUpdater().GetForUpdateAsync<User>(_userId);
                  await LetTheHeldUnitOfWorkComplete();
                  user.ChangeEmail("third@example.com");
               });
            }

            [PCT] public void the_users_history_has_the_email_changes_of_all_three_units_of_work() => EmailChangesInTheUsersHistory.Must().Be(3);
         }
      }
   }
}
