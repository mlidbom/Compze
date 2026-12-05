using System.Data.Common;
using System.Threading.Channels;
using Compze.DbPool.Service._private.Engines;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.DbPool._internal.Tasks;

namespace Compze.DbPool.Service._private.Instances;

///<summary>A SQL instance the service lends databases on: it takes the instance's lock, and lends, takes back, empties and drops the pool's<br/>
/// databases there for as long as it holds it. When it loses the lock with the ownership connection, it lends nothing until it has taken<br/>
/// the lock again, and the requests waiting meanwhile wait for that. Each time it takes the lock, it knows nothing of the reservations made<br/>
/// before: it resets each database of the pool it finds, and lends it again once empty.</summary>
///<remarks>Everything it does with what it keeps of the pools and databases, it does one piece of work at a time, on one task: what the<br/>
/// pools ask, the outcome of each creation, check, reset and drop, and a tick each second. Creating, checking, emptying and dropping databases runs on tasks<br/>
/// of its own, beside it, so that no pool waits for a reset to reserve a database that is ready.</remarks>
sealed partial class OwnedSqlInstance : IAsyncDisposable
{
   ///<summary>How many retired databases the service drops at once. Nothing waits for a drop, and a drop can cost every test on the server:<br/>
   /// PostgreSQL's <c>DROP DATABASE</c> waits for a checkpoint of the whole cluster, which took a minute in a full test run.</summary>
   const int MostDropsAtOnce = 2;
   static readonly TimeSpan BetweenTicks = TimeSpan.FromSeconds(1);
   static readonly TimeSpan BetweenAttemptsToTakeTheLock = TimeSpan.FromSeconds(2);

   ///<summary>How long a service that starts tries to take the lock of an instance that another service holds, before it refuses to start: a<br/>
   /// service killed a moment ago holds it until its server has noticed that its connection ended.</summary>
   static readonly TimeSpan PatienceWithAnotherOwnerAtTheStart = TimeSpan.FromSeconds(10);

   ///<summary>How long a pool may stay open with no database reserved before the service forgets it: one whose process ended without<br/>
   /// returning it would stay in the service's memory for good otherwise.</summary>
   static readonly TimeSpan PoolsWithNothingReservedAreForgottenAfter = TimeSpan.FromDays(1);

   readonly ServedSqlInstance _instance;
   readonly string _poolName;
   readonly int _maximumNumberOfDatabases;

   ///<summary>How long a request waits for the service to own the instance, and a reservation for a database to be ready, before the service<br/>
   /// refuses it: <see cref="DbPoolServiceConfiguration.HowLongAPoolWaits"/>.</summary>
   readonly TimeSpan _patienceOfARequest;
   readonly Channel<Work> _work = Channel.CreateUnbounded<Work>(new UnboundedChannelOptions { SingleReader = true });
   readonly CancellationTokenSource _stopping = new();
   readonly Task _doingTheWork;
   readonly Task _ticking;
   readonly List<Task> _backgroundWork = [];
   readonly DateTime _createdAt = DateTime.UtcNow;
   readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

   //What follows is read and changed by the task that does the work alone.
   Ownership? _ownership;
   int _lastEpoch;
   DateTime _nextAttemptToTakeTheLock = DateTime.MinValue;
   string _whyNotOwned = "it hasn't tried to take the lock yet";
   readonly List<Request> _waiting = [];
   readonly HashSet<long> _dropsUnderWay = [];

   internal OwnedSqlInstance(ServedSqlInstance instance, DbPoolServiceConfiguration configuration)
   {
      _instance = instance;
      _poolName = configuration.PoolName;
      _maximumNumberOfDatabases = configuration.MaximumNumberOfDatabases;
      _patienceOfARequest = configuration.HowLongAPoolWaits;
      _work.Writer.TryWrite(Tick.Instance);
      _doingTheWork = Task.Run(DoTheWorkUntilStoppedAsync);
      _ticking = Task.Run(TickUntilStoppedAsync);
   }

   ///<summary>The name of the lock on the instance that makes one service the owner of the pool's databases there.</summary>
   string LockName => $"Compze.DbPool:{_poolName}";

   ///<summary>Completes once the service owns the instance, or once it has failed to reach it, as when its server hasn't started yet: then it<br/>
   /// goes on trying in the background. Fails with <see cref="AnotherServiceOwnsTheInstanceException"/> when another service holds the<br/>
   /// instance's lock throughout <see cref="PatienceWithAnotherOwnerAtTheStart"/>.</summary>
   internal Task Started => _started.Task;

   internal Task<PoolOpened> OpenPoolAsync(Guid poolId, TimeSpan reservationLength) => AskAsync(new OpenPoolRequest(poolId, reservationLength, DeadlineOfARequest()));

   internal Task<DatabaseReserved> ReserveAsync(Guid poolId, string reservationName, Schema schema) => AskAsync(new ReserveRequest(poolId, reservationName, schema, DeadlineOfARequest()));

   internal Task<PoolReturned> ReturnAsync(Guid poolId) => AskAsync(new ReturnRequest(poolId, DeadlineOfARequest()));

   DateTime DeadlineOfARequest() => DateTime.UtcNow + _patienceOfARequest;

   Task<TAnswer> AskAsync<TAnswer>(Request<TAnswer> request) where TAnswer : AnswerOfTheDbPoolService
   {
      if(!_work.Writer.TryWrite(request)) request.Refuse("The DbPool service is stopping.");
      return request.Answer;
   }

   async Task DoTheWorkUntilStoppedAsync()
   {
      try
      {
         while(await _work.Reader.WaitToReadAsync(_stopping.Token).caf())
            while(_work.Reader.TryRead(out var work))
               await DoGuardedAsync(work).caf();
      }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) //How the loop is told that the service stops.
      {
      }
      catch(DbException) when(_stopping.IsCancellationRequested) //How SqlClient tells it, when the stop cancels a statement of the work under way: "Operation cancelled by user."
      {
      }
      finally
      {
         _waiting.ForEach(request => request.Refuse("The DbPool service stopped."));
         _started.TrySetCanceled();
      }
   }

   async Task DoGuardedAsync(Work work)
   {
      try
      {
         await DoAsync(work).caf();
      }
#pragma warning disable CA1031 // The guard around one piece of the work, which the rest must outlive: the failure is logged, and since it may have come from the ownership connection, the ownership is given up and taken anew.
      catch(Exception failure) when(!_stopping.IsCancellationRequested)
#pragma warning restore CA1031
      {
         await LoseTheOwnershipAsync(failure).caf();
      }
   }

   async Task DoAsync(Work work)
   {
      switch(work)
      {
         case Request request:
            _waiting.Add(request);
            break;
         case Tick:
            await TickAsync().caf();
            break;
         case DatabasePreparedForARequest prepared:
            TakeIn(prepared);
            break;
         case DatabaseReset reset:
            TakeIn(reset);
            break;
         case ReturnedDatabasesChecked check:
            TakeIn(check);
            break;
         case DatabaseEmptied emptied:
            TakeIn(emptied);
            break;
         case DatabaseDropped dropped:
            TakeIn(dropped);
            break;
      }

      ServeTheWaiting();
      StartResets();
      StartEmptyings();
   }

   async Task TickAsync()
   {
      if(_ownership == null) await TryToTakeTheLockAsync().caf();
      if(_ownership is {} ownership)
      {
         await ownership.AssertTheLockIsHeldAsync(_stopping.Token).caf();
         var now = DateTime.UtcNow;
         RetireTheDatabasesWhoseReservationsEnded(ownership, now);
         ForgetThePoolsLeftOpen(ownership, now);
         StartDrops(ownership);
      }

      foreach(var expired in _waiting.Where(it => it.Deadline < DateTime.UtcNow).ToList())
      {
         _waiting.Remove(expired);
         expired.Refuse(WhyNotServed(expired));
      }
   }

   string WhyNotServed(Request request)
   {
      if(_ownership is not {} ownership) return $"The DbPool service doesn't own {_instance.Description} under the pool name '{_poolName}': {_whyNotOwned}.";
      if(request is not ReserveRequest) return $"The DbPool service didn't get to it within {_patienceOfARequest.TotalSeconds} seconds.";
      var reserved = ownership.Databases.Where(it => it.State == PoolDatabaseState.Reserved).ToList();
      var pools = reserved.Select(it => it.PoolId).Distinct().Count();
      return $"No database of {_instance.Description} was ready within {_patienceOfARequest.TotalSeconds} seconds: {reserved.Count} of the {_maximumNumberOfDatabases} the service may create were reserved, by {pools} {(pools == 1 ? "pool" : "pools")}, and the others were being reset or created. A pool that waits for a database keeps the ones it holds: when more tests hold databases at once than there are databases, run fewer at once.";
   }

   async Task TryToTakeTheLockAsync()
   {
      if(DateTime.UtcNow < _nextAttemptToTakeTheLock) return;
      _nextAttemptToTakeTheLock = DateTime.UtcNow + BetweenAttemptsToTakeTheLock;
      var ownershipConnection = _instance.NewOwnershipConnection(LockName);
      Ownership? ownership = null;
      try
      {
         await ownershipConnection.OpenAsync(_stopping.Token).caf();
         if(!await _instance.TryTakeTheLockAsync(ownershipConnection, LockName, _stopping.Token).caf())
         {
            var sessionHoldingTheLock = await _instance.DescriptionOfTheSessionHoldingTheLockAsync(ownershipConnection, LockName, _stopping.Token).caf();
            NotOwned($"another DbPool service holds the lock '{LockName}' on it: {sessionHoldingTheLock}");
            if(DateTime.UtcNow - _createdAt >= PatienceWithAnotherOwnerAtTheStart)
               _started.TrySetException(new AnotherServiceOwnsTheInstanceException(_instance.Description, LockName, sessionHoldingTheLock, PatienceWithAnotherOwnerAtTheStart));
            return;
         }

         var namesOfTheDatabases = await _instance.NamesOfDatabasesStartingWithAsync($"{_poolName}_", _stopping.Token).caf();
         _lastEpoch++;
#pragma warning disable CA2000 // Kept as _ownership, which the work disposes when it loses the ownership and when the service stops.
         ownership = Ownership.TakenOver(ownershipConnection, _lastEpoch, _poolName, namesOfTheDatabases);
#pragma warning restore CA2000
         _ownership = ownership;
         _dropsUnderWay.Clear();
         ServiceLog.Info($"The DbPool service owns {_instance.Description} under the pool name '{_poolName}'. It resets the {ownership.Databases.Count()} databases of the pool it found there, and lends each again once empty.");
         _started.TrySetResult();
      }
#pragma warning disable CA1031 // The guard around one attempt to take the lock: whatever it failed with is why the service doesn't own the instance, which a refusal tells, and it tries again.
      catch(Exception failure) when(!_stopping.IsCancellationRequested)
#pragma warning restore CA1031
      {
         NotOwned($"{failure.GetType().Name}: {failure.Message}");
         _started.TrySetResult(); //The instance is unreachable for now, as when its server hasn't started: the service starts, and goes on trying.
      }
      finally
      {
         //Another service holds the lock, or the attempt failed, or the service's stop cut it short, perhaps with the lock taken.
         if(ownership == null) await ownershipConnection.DisposeAsync().caf();
      }
   }

   ///<summary>Logs why the service doesn't own the instance, when the reason changes: it tries again every few seconds.</summary>
   void NotOwned(string why)
   {
      if(why != _whyNotOwned) ServiceLog.Warning($"The DbPool service doesn't own {_instance.Description} under the pool name '{_poolName}': {why}. It tries again every {BetweenAttemptsToTakeTheLock.TotalSeconds} seconds.");
      _whyNotOwned = why;
   }

   async Task LoseTheOwnershipAsync(Exception failure)
   {
      ServiceLog.Error(failure, $"The DbPool service gives up its ownership of {_instance.Description}, and takes it again, resetting the databases it lent.");
      NotOwned($"it gave the lock up after {failure.GetType().Name}: {failure.Message}");
      if(_ownership is {} ownership)
      {
         _ownership = null;
         await ownership.DisposeAsync().caf();
      }
   }

   void ServeTheWaiting()
   {
      if(_ownership is not {} ownership) return;
      foreach(var request in _waiting.ToList())
         if(request.TryServe(this, ownership))
            _waiting.Remove(request);
   }

   ///<summary>Retires each database whose reservation ended: its name is never lent again, so the pool that held it, if it still runs, can't<br/>
   /// write into the next borrower's database.</summary>
   void RetireTheDatabasesWhoseReservationsEnded(Ownership ownership, DateTime now)
   {
      foreach(var ended in ownership.Databases.Where(it => it.ReservationHasEndedAt(now)).ToList())
      {
         ServiceLog.Warning($"The reservation of {ended} ended at {ended.ReservedUntil:O}, before its pool returned it: the database is retired.");
         ownership.Update(ended.Retired());
      }
   }

   static void ForgetThePoolsLeftOpen(Ownership ownership, DateTime now)
   {
      var poolsHoldingDatabases = ownership.Databases.Where(it => it.State == PoolDatabaseState.Reserved).Select(it => it.PoolId).ToHashSet();
      foreach(var forgotten in ownership.Pools.Where(it => it.OpenedAt < now - PoolsWithNothingReservedAreForgottenAfter && !poolsHoldingDatabases.Contains(it.Id)).ToList())
         ownership.Forget(forgotten);
   }

   ///<summary>Starts preparing a database for <paramref name="request"/>, when none set up with its schema is ready: an empty one it sets up,<br/>
   /// else a new one it creates and sets up, while fewer exist than it may create, else one set up otherwise, which it empties and sets up.</summary>
   bool TryToStartPreparingADatabaseFor(ReserveRequest request, Ownership ownership)
   {
      if(ownership.ReadyDatabaseSetUpWith(Schema.None) is {} empty)
         StartPreparing(empty.BeingPrepared(), request, ownership, makingItEmpty: null);
      else if(ownership.NumberOfDatabasesInService < _maximumNumberOfDatabases)
         StartPreparing(ownership.BeingCreated(), request, ownership, makingItEmpty: _instance.CreateEmptyDatabaseAsync);
      else if(ownership.ReadyDatabaseReservedLast() is {} setUpOtherwise)
         StartPreparing(setUpOtherwise.BeingPrepared(), request, ownership, makingItEmpty: _instance.ResetDatabaseAsync);
      else
         return false;
      return true;
   }

   ///<summary>Has <paramref name="database"/> made empty by <paramref name="makingItEmpty"/>, unless it is empty already, and set up with the<br/>
   /// schema of <paramref name="request"/>, in the background.</summary>
   void StartPreparing(PoolDatabase database, ReserveRequest request, Ownership ownership, Func<string, CancellationToken, Task>? makingItEmpty)
   {
      ownership.Update(database);
      var epoch = ownership.Epoch;
      InTheBackground(async () =>
      {
         if(makingItEmpty != null) await makingItEmpty(database.Name, _stopping.Token).caf();
         if(request.Schema.IsNone) return new DatabasePreparedForARequest(database.Id, epoch, request, DatabaseSetUp.None);
         await _instance.SetUpAsync(database.Name, request.Schema.Statements, _stopping.Token).caf();
         var setUp = new DatabaseSetUp(request.Schema, await _instance.CatalogOfAsync(database.Name, _stopping.Token).caf());
         return new DatabasePreparedForARequest(database.Id, epoch, request, setUp);
      }, failure => new DatabasePreparedForARequest(database.Id, epoch, request, DatabaseSetUp.None, failure));
   }

   ///<summary>Starts checking the tables of the databases set up with tables that <paramref name="request"/> returned, <paramref name="returnedAsReserved"/><br/>
   /// as they were while reserved: comparing each one's catalog with the one it had right after its set-up.</summary>
   void StartChecking(ReturnRequest request, IReadOnlyList<PoolDatabase> returnedAsReserved, Ownership ownership)
   {
      var epoch = ownership.Epoch;
      InTheBackground(async () =>
      {
         var databases = await Task.WhenAll(returnedAsReserved.Select(async database =>
         {
            var catalog = await _instance.CatalogOfAsync(database.Name, _stopping.Token).caf();
            return new TablesOfAReturnedDatabase(database, catalog.ChangesSince(database.SetUp.CatalogAfterwards ?? throw new InvalidOperationException($"{database} is checked for changes to its tables, but was set up with none.")));
         })).caf();
         return new ReturnedDatabasesChecked(request, epoch, databases);
      }, failure => new ReturnedDatabasesChecked(request, epoch, failure));
   }

   ///<summary>Starts emptying each returned database found with the tables it was set up with: the service deletes its rows and keeps its<br/>
   /// tables, to lend it again with them.</summary>
   void StartEmptyings()
   {
      if(_ownership is not {} ownership) return;
      foreach(var needsEmptying in ownership.Databases.Where(it => it.State == PoolDatabaseState.NeedsEmptying).ToList())
      {
         var beingPrepared = needsEmptying.BeingPrepared();
         ownership.Update(beingPrepared);
         var epoch = ownership.Epoch;
         InTheBackground(async () =>
         {
            await _instance.EmptyAsync(beingPrepared.Name, _stopping.Token).caf();
            return new DatabaseEmptied(beingPrepared.Id, epoch);
         }, failure => new DatabaseEmptied(beingPrepared.Id, epoch, failure));
      }
   }

   void StartResets()
   {
      if(_ownership is not {} ownership) return;
      foreach(var needsReset in ownership.Databases.Where(it => it.State == PoolDatabaseState.NeedsReset).ToList())
      {
         var beingPrepared = needsReset.BeingPrepared();
         ownership.Update(beingPrepared);
         var epoch = ownership.Epoch;
         InTheBackground(async () =>
         {
            await _instance.ResetDatabaseAsync(beingPrepared.Name, _stopping.Token).caf();
            return new DatabaseReset(beingPrepared.Id, epoch);
         }, failure => new DatabaseReset(beingPrepared.Id, epoch, failure));
      }
   }

   void StartDrops(Ownership ownership)
   {
      foreach(var retired in ownership.Databases.Where(it => it.State == PoolDatabaseState.Retired && !_dropsUnderWay.Contains(it.Id)).Take(MostDropsAtOnce - _dropsUnderWay.Count).ToList())
      {
         _dropsUnderWay.Add(retired.Id);
         var epoch = ownership.Epoch;
         InTheBackground(async () => new DatabaseDropped(retired.Id, epoch, dropped: await _instance.TryDropUnusedDatabaseAsync(retired.Name, _stopping.Token).caf()),
                         failure => new DatabaseDropped(retired.Id, epoch, dropped: false, failure));
      }
   }

   void TakeIn(DatabasePreparedForARequest prepared)
   {
      var request = prepared.ForRequest;
      request.IsPreparingADatabase = false;
      if(_ownership is not {} ownership || ownership.Epoch != prepared.Epoch) return;
      if(ownership.DatabaseWithId(prepared.DatabaseId) is not { State: PoolDatabaseState.Preparing } database) return;
      if(prepared.Failure is {} failure)
      {
         ServiceLog.Error(failure, $"Preparing {database} with {request.Schema} failed: it is retired.");
         ownership.Update(database.Retired());
         return;
      }

      var ready = database.MadeReady(prepared.SetUp);
      if(_waiting.Contains(request) && request.TryReserve(this, ready, ownership))
         _waiting.Remove(request);
      else
         ownership.Update(ready);
   }

   void TakeIn(DatabaseReset reset)
   {
      if(_ownership is not {} ownership || ownership.Epoch != reset.Epoch) return;
      if(ownership.DatabaseWithId(reset.DatabaseId) is not { State: PoolDatabaseState.Preparing } database) return;
      if(reset.Failure is {} failure)
      {
         ServiceLog.Error(failure, $"Resetting {database} failed: it is retired.");
         ownership.Update(database.Retired());
      } else
      {
         ownership.Update(database.MadeReady(DatabaseSetUp.None));
      }
   }

   void TakeIn(DatabaseEmptied emptied)
   {
      if(_ownership is not {} ownership || ownership.Epoch != emptied.Epoch) return;
      if(ownership.DatabaseWithId(emptied.DatabaseId) is not { State: PoolDatabaseState.Preparing } database) return;
      if(emptied.Failure is {} failure)
      {
         ServiceLog.Error(failure, $"Emptying {database} failed: it is retired.");
         ownership.Update(database.Retired());
      } else
      {
         ownership.Update(database.MadeReady(database.SetUp));
      }
   }

   ///<summary>Has each database the check found with its tables as set up emptied, and each found changed reset, and answers the return. Under<br/>
   /// an ownership lost since, it only accepts the return: the ownership taken since resets every database it found.</summary>
   void TakeIn(ReturnedDatabasesChecked check)
   {
      var request = check.ForRequest;
      _waiting.Remove(request);
      if(_ownership is not {} ownership || ownership.Epoch != check.Epoch)
      {
         request.AcceptUnchecked();
         return;
      }

      if(check.Failure is {} failure)
      {
         ServiceLog.Error(failure, "Checking the tables of the databases a pool returned failed: they are retired.");
         foreach(var asReserved in request.DatabasesBeingChecked ?? throw new InvalidOperationException("A check of returned databases failed, but the return names none being checked."))
            ownership.Update(ownership.TheDatabaseWithId(asReserved.Id).Retired());
         request.AcceptUnchecked();
         return;
      }

      foreach(var checkedDatabase in check.Databases)
      {
         var beingChecked = ownership.TheDatabaseWithId(checkedDatabase.AsReserved.Id);
         if(!checkedDatabase.AreAsSetUp) ServiceLog.Warning($"A pool returned {checkedDatabase}. Its tables are other than it was set up with, so the service refused the return, and resets it to no tables.");
         ownership.Update(checkedDatabase.AreAsSetUp ? beingChecked.FoundAsItWasSetUp() : beingChecked.FoundChanged());
      }

      request.AnswerWith(check.Databases);
   }

   void TakeIn(DatabaseDropped dropped)
   {
      if(_ownership is not {} ownership || ownership.Epoch != dropped.Epoch) return;
      _dropsUnderWay.Remove(dropped.DatabaseId);
      if(dropped.Failure != null) ServiceLog.Warning(dropped.Failure, $"Dropping the retired database with id {dropped.DatabaseId} failed. The service tries again.");
      if(dropped.Dropped && ownership.DatabaseWithId(dropped.DatabaseId) is { State: PoolDatabaseState.Retired } database) ownership.Forget(database);
   }

   ///<summary>Runs <paramref name="work"/> beside the work of the instance, and hands its outcome to that work. A failure is an outcome too,<br/>
   /// which <paramref name="outcomeOfAFailure"/> makes.</summary>
   void InTheBackground(Func<Task<Work>> work, Func<Exception, Work> outcomeOfAFailure)
   {
      var running = Task.Run(async () =>
      {
         Work outcome;
         try
         {
            outcome = await work().caf();
         }
#pragma warning disable CA1031 // The guard around one creation, reset or drop: its failure is its outcome, which the work of the instance logs and acts on.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            outcome = outcomeOfAFailure(failure);
         }

         _work.Writer.TryWrite(outcome);
      });
      _backgroundWork.RemoveAll(it => it.IsCompleted);
      _backgroundWork.Add(running);
   }

   async Task TickUntilStoppedAsync()
   {
      using var timer = new PeriodicTimer(BetweenTicks);
      try
      {
         while(await timer.WaitForNextTickAsync(_stopping.Token).caf()) _work.Writer.TryWrite(Tick.Instance);
      }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) //How the loop is told that the service stops.
      {
      }
   }

   ///<summary>Stops lending, refuses the requests still waiting, waits for the creations, resets and drops under way, which it cancels,<br/>
   /// and ends the ownership connection, which releases the lock.</summary>
   public async ValueTask DisposeAsync()
   {
      if(_stopping.IsCancellationRequested) return;
      _work.Writer.TryComplete();
      await _stopping.CancelAsync().caf();
      await _ticking.caf();
      await _doingTheWork.caf();
      if(_ownership != null) await _ownership.DisposeAsync().caf(); //The work has ended, which alone reads and changes it.
      await Task.WhenAll(_backgroundWork).caf(ConfigureAwaitOptions.SuppressThrowing);
      _stopping.Dispose();
   }
}
