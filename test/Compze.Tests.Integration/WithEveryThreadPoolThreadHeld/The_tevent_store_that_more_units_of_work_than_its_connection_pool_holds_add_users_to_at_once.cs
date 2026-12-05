using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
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

///<summary>A tevent store that nothing has used, to which <see cref="UnitsOfWork"/> synchronous units of work add a user each, all at once,<br/>
/// each on a thread of its own, while every thread-pool thread is held (<see cref="EveryThreadPoolThreadHeld"/>). They are more than the<br/>
/// database providers' pools hold connections by default, a hundred, so most wait for a connection while the others run. And, the<br/>
/// database being new, they all wait for its reservation, and for the two connections of the type-id interner as they intern the user's<br/>
/// tevent types. Every one finishing shows that none of these waits needs a pool thread.</summary>
///<remarks>Each unit of work holds a connection of the provider's pool through its transaction, and gives it back as the transaction<br/>
/// completes. A database layer that needs a free thread-pool thread to send what it asks, as Npgsql does for a synchronous command of<br/>
/// several statements, or to hand a connection given back to the next unit of work waiting for one, as Npgsql's pool does, stalls here<br/>
/// at once.</remarks>
[Collection(nameof(SpecificationsHoldingEveryThreadPoolThread))]
public class The_tevent_store_that_more_units_of_work_than_its_connection_pool_holds_add_users_to_at_once : UniversalTestBase
{
   ///<summary>More than the database providers' pools hold connections by default, a hundred.</summary>
   const int UnitsOfWork = 128;

   ///<summary>Longer than <see cref="EveryThreadPoolThreadHeld.PatienceForACallThatNeedsNoPoolThread"/>: reserving the database, and the<br/>
   /// units of work waiting for each other's connections, take seconds on a busy database server.</summary>
   static readonly TimeSpan PatienceForEveryUnitOfWork = TimeSpan.FromSeconds(30);

   readonly IDependencyInjectionContainer _container;
   readonly EntityId[] _userIds = [..Enumerable.Range(0, UnitsOfWork).Select(_ => EntityId.New())];

   public The_tevent_store_that_more_units_of_work_than_its_connection_pool_holds_add_users_to_at_once() =>
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             declareTeventStoreTaggregates: store => store.Taggregate<User>());

   protected override async Task DisposeAsyncInternal() => await _container.DisposeAsync();

   [PCT] public void every_user_is_stored() =>
      EveryThreadPoolThreadHeld.Run(() =>
                                {
                                   AddEveryUserAtOnce();
                                   return UsersWhoseStoredEmailIsNotTheirs();
                                },
                                PatienceForEveryUnitOfWork)
                               .Must().BeEmpty();

   ///<summary>Runs a unit of work adding each user, all at once, each on a thread of its own, and waits until every one has finished.<br/>
   /// Throws what they threw, if any did.</summary>
   void AddEveryUserAtOnce()
   {
      var failures = new ConcurrentQueue<ExceptionDispatchInfo>();
      var threads = _userIds.Select(userId => new Thread(() => AddAUser(userId, failures)) { IsBackground = true, Name = "a unit of work adding a user" }).ToList();
      threads.ForEach(thread => thread.Start());
      threads.ForEach(thread => thread.Join());
      if(failures.Count == 1) failures.Single().Throw();
      if(failures.Count > 1) throw new AggregateException(failures.Select(it => it.SourceException));
   }

#pragma warning disable CA1031 // A thread's entry point: the failure is handed to the specification, which rethrows it.
   void AddAUser(EntityId userId, ConcurrentQueue<ExceptionDispatchInfo> failures)
   {
      try
      {
         _container.ExecuteUnitOfWork(unitOfWork => User.Register(unitOfWork.TaggregateStoreUpdater(), EmailOf(userId), "password", userId));
      }
      catch(Exception failure)
      {
         failures.Enqueue(ExceptionDispatchInfo.Capture(failure));
      }
   }
#pragma warning restore CA1031

   EntityId[] UsersWhoseStoredEmailIsNotTheirs() =>
      _container.ExecuteUnitOfWork(unitOfWork => _userIds.Where(userId => unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(userId).Email != EmailOf(userId)).ToArray());

   static string EmailOf(EntityId userId) => $"{userId}@example.com";
}
