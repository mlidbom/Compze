using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Compze.Abstractions;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Tests.Common;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.Threading;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Tests.Integration.CQRS;
using Xunit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.WithAnExhaustedThreadPool;

///<summary>A tevent store that nothing has used, to which <see cref="UnitsOfWork"/> synchronous units of work add a user each, all at once,<br/>
/// each on a thread of its own, while the thread pool is exhausted (<see cref="ExhaustedThreadPool"/>). The database being new,<br/>
/// they all wait for its reservation, and for the type-id interner's two connections as they intern the user's tevent types. Every one<br/>
/// finishing shows that none of these waits needs a pool thread.</summary>
///<remarks>A database layer that needs a free thread-pool thread to send a command, as Npgsql does for a synchronous command of several<br/>
/// statements, or to pass a released connection to the next waiting caller, as Npgsql's pool does, stalls here at once.</remarks>
[Collection(nameof(ThreadPoolExhaustingSpecifications))]
public class The_tevent_store_none_has_used_that_sixty_four_units_of_work_add_users_to_at_once : UniversalTestBase
{
   ///<summary>Far more than the type-id interner's pool of its own holds connections, two, and fewer than a database server accepts by<br/>
   /// default, a hundred on PostgreSQL. Each unit of work holds a connection of the database's pool through its transaction, so more<br/>
   /// of them than the server accepts would cause it to reject some: the providers' pools hold a hundred by default.</summary>
   const int UnitsOfWork = 64;

   ///<summary>Longer than the default of <see cref="ExhaustedThreadPool.Run{TResult}"/>: reserving the database, and the<br/>
   /// units of work waiting for the interner's connections, take seconds on a busy database server.</summary>
   static readonly WaitTimeout AllUnitsOfWorkTimeout = WaitTimeout.Seconds(30);

   readonly IDependencyInjectionContainer _container;
   readonly EntityId[] _userIds = [..Enumerable.Range(0, UnitsOfWork).Select(_ => EntityId.New())];

   public The_tevent_store_none_has_used_that_sixty_four_units_of_work_add_users_to_at_once() =>
      _container = TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                             declareTeventStoreTaggregates: store => store.Taggregate(dependencies => new User(dependencies)));

   protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

   [PCT] public void every_user_is_stored() =>
      ExhaustedThreadPool.RunWithTimeoutDump(() =>
                                             {
                                                AddUsersConcurrently();
                                                return FindUserIdsWithMismatchedEmail();
                                             },
                                             AllUnitsOfWorkTimeout)
                         .Must().BeEmpty();

   ///<summary>Runs a unit of work adding each user, all at once, each on a thread of its own, and waits until every one has finished.<br/>
   /// Throws what they threw, if any did.</summary>
   void AddUsersConcurrently()
   {
      var failures = new ConcurrentQueue<ExceptionDispatchInfo>();
      var threads = _userIds.Select(userId => new Thread(() => AddUser(userId, failures)) { IsBackground = true, Name = "a unit of work adding a user" }).ToList();
      threads.ForEach(thread => thread.Start());
      threads.ForEach(thread => thread.Join());
      if(failures.Count == 1) failures.Single().Throw();
      if(failures.Count > 1) throw new AggregateException(failures.Select(it => it.SourceException));
   }

#pragma warning disable CA1031 // A thread's entry point: the failure is passed to the specification, which rethrows it.
   void AddUser(EntityId userId, ConcurrentQueue<ExceptionDispatchInfo> failures)
   {
      try
      {
         _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => User.Register(unitOfWork.TaggregateStoreUpdater(), GetExpectedEmail(userId), "password", userId));
      }
      catch(Exception failure)
      {
         failures.Enqueue(ExceptionDispatchInfo.Capture(failure));
      }
   }
#pragma warning restore CA1031

   EntityId[] FindUserIdsWithMismatchedEmail() =>
      _container.ScopeFactory.ExecuteUnitOfWork(unitOfWork => _userIds.Where(userId => unitOfWork.TaggregateStoreUpdater().GetForUpdate<User>(userId).Email != GetExpectedEmail(userId)).ToArray());

   static string GetExpectedEmail(EntityId userId) => $"{userId}@example.com";
}
