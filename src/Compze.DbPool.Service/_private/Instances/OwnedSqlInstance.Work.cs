using Compze.Contracts;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;

namespace Compze.DbPool.Service._private.Instances;

sealed partial class OwnedSqlInstance
{
   ///<summary>A piece of the work of an <see cref="OwnedSqlInstance"/>, which it does one at a time.</summary>
   abstract class Work;

   ///<summary>Each second: take the lock if the service doesn't hold it, retire the databases whose reservations ended, drop the retired<br/>
   /// ones nobody is connected to, and refuse the tommands that have waited too long.</summary>
   sealed class Tick : Work
   {
      internal static readonly Tick Instance = new();
   }

   ///<summary>The outcome of preparing a database for <see cref="ForRequest"/>, under the ownership <see cref="Epoch"/>: creating it, or emptying<br/>
   /// it, and setting it up with the request's <see cref="ReserveRequest.Schema"/>.</summary>
   sealed class DatabasePreparedForARequest : Work
   {
      internal DatabasePreparedForARequest(long databaseId, int epoch, ReserveRequest forRequest, DatabaseSetUp setUp, Exception? failure = null)
      {
         DatabaseId = databaseId;
         Epoch = epoch;
         ForRequest = forRequest;
         SetUp = setUp;
         Failure = failure;
      }

      internal long DatabaseId { get; }
      internal int Epoch { get; }
      internal ReserveRequest ForRequest { get; }

      ///<summary>The request's schema, and the catalog the database had right after it was set up with it.</summary>
      internal DatabaseSetUp SetUp { get; }

      ///<summary>What preparing it failed with, or null when it succeeded.</summary>
      internal Exception? Failure { get; }
   }

   ///<summary>The outcome of resetting a database returned to the service, under the ownership <see cref="Epoch"/>.</summary>
   sealed class DatabaseReset : Work
   {
      internal DatabaseReset(long databaseId, int epoch, Exception? failure = null)
      {
         DatabaseId = databaseId;
         Epoch = epoch;
         Failure = failure;
      }

      internal long DatabaseId { get; }
      internal int Epoch { get; }

      ///<summary>What resetting it failed with, or null when it succeeded.</summary>
      internal Exception? Failure { get; }
   }

   ///<summary>The outcome of emptying a returned database that was set up with tables, under the ownership <see cref="Epoch"/>: emptied of its<br/>
   /// rows, keeping its tables, or reset to no tables, since its tables had changed.</summary>
   sealed class DatabaseEmptied : Work
   {
      DatabaseEmptied(long databaseId, int epoch, bool keptItsTables, IReadOnlyList<string> changesToItsTables, Exception? failure)
      {
         DatabaseId = databaseId;
         Epoch = epoch;
         KeptItsTables = keptItsTables;
         ChangesToItsTables = changesToItsTables;
         Failure = failure;
      }

      internal static DatabaseEmptied KeepingItsTables(long databaseId, int epoch) => new(databaseId, epoch, keptItsTables: true, [], failure: null);

      internal static DatabaseEmptied ToNoTables(long databaseId, int epoch, IReadOnlyList<string> changesToItsTables) =>
         new(databaseId, epoch, keptItsTables: false, changesToItsTables, failure: null);

      internal static DatabaseEmptied Failed(long databaseId, int epoch, Exception failure) => new(databaseId, epoch, keptItsTables: false, [], failure);

      internal long DatabaseId { get; }
      internal int Epoch { get; }
      internal bool KeptItsTables { get; }

      ///<summary>How its catalog differed from the one it had right after its set-up, when it did.</summary>
      internal IReadOnlyList<string> ChangesToItsTables { get; }

      ///<summary>What emptying it failed with, or null when it succeeded.</summary>
      internal Exception? Failure { get; }
   }

   ///<summary>The outcome of trying to drop a retired database, under the ownership <see cref="Epoch"/>: <see cref="Dropped"/> is false while a<br/>
   /// connection to it is open.</summary>
   sealed class DatabaseDropped : Work
   {
      internal DatabaseDropped(long databaseId, int epoch, bool dropped, Exception? failure = null)
      {
         DatabaseId = databaseId;
         Epoch = epoch;
         Dropped = dropped;
         Failure = failure;
      }

      internal long DatabaseId { get; }
      internal int Epoch { get; }
      internal bool Dropped { get; }
      internal Exception? Failure { get; }
   }

   ///<summary>A tommand of a pool, which waits until the service has served it or refused it, or until its <see cref="Deadline"/>.</summary>
   abstract class Request : Work
   {
      protected Request(DateTime deadline) => Deadline = deadline;

      internal DateTime Deadline { get; }

      ///<summary>Serves the request if the service can now: returns whether it did, answering it, or whether it refused it.</summary>
      internal abstract bool TryServe(OwnedSqlInstance instance, Ownership ownership);

      internal abstract void Refuse(string why);
   }

   abstract class Request<TAnswer> : Request where TAnswer : AnswerOfTheDbPoolService
   {
      readonly TaskCompletionSource<TAnswer> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

      protected Request(DateTime deadline) : base(deadline) {}

      internal Task<TAnswer> Answer => _answer.Task;

      protected bool Answered(TAnswer answer)
      {
         _answer.TrySetResult(answer);
         return true;
      }

      internal override void Refuse(string why) => _answer.TrySetResult(RefusalSaying(why));

      protected abstract TAnswer RefusalSaying(string why);
   }

   sealed class OpenPoolRequest : Request<PoolOpened>
   {
      readonly TimeSpan _reservationLength;

      internal OpenPoolRequest(TimeSpan reservationLength, DateTime deadline) : base(deadline) => _reservationLength = reservationLength;

      internal override bool TryServe(OwnedSqlInstance instance, Ownership ownership)
      {
         var pool = new Pool(Guid.CreateVersion7(), _reservationLength, DateTime.UtcNow);
         ownership.Add(pool);
         return Answered(new PoolOpened(pool.Id));
      }

      protected override PoolOpened RefusalSaying(string why) => PoolOpened.Refused(why);
   }

   ///<summary>A pool's request for a database for a reservation name, set up with <see cref="Schema"/>: the database already reserved for the pool<br/>
   /// under the name, else a ready one set up with the schema, else one the service prepares for it, else it waits for one.</summary>
   sealed class ReserveRequest : Request<DatabaseReserved>
   {
      readonly Guid _poolId;
      readonly string _reservationName;

      internal ReserveRequest(Guid poolId, string reservationName, Schema schema, DateTime deadline) : base(deadline)
      {
         _poolId = poolId;
         _reservationName = reservationName;
         Schema = schema;
      }

      ///<summary>The tables the pool asks for in the database.</summary>
      internal Schema Schema { get; }

      ///<summary>Whether the service is preparing a database for this request: it prepares no other for it meanwhile.</summary>
      internal bool IsPreparingADatabase { get; set; }

      internal override bool TryServe(OwnedSqlInstance instance, Ownership ownership)
      {
         if(ownership.PoolWithId(_poolId) == null) return Answered(DatabaseReserved.Refused($"No pool with the id {_poolId} is open: it was returned, or this service never opened it."));
         if(ownership.DatabaseReservedFor(_poolId, _reservationName) is {} reserved) return Answered(new DatabaseReserved(reserved.Name, instance._instance.ConnectionStringFor(reserved.Name)));
         if(ownership.ReadyDatabaseSetUpWith(Schema) is {} ready) return TryReserve(instance, ready, ownership);
         if(!IsPreparingADatabase) IsPreparingADatabase = instance.TryToStartPreparingADatabaseFor(this, ownership);
         return false;
      }

      ///<summary>Reserves <paramref name="database"/>, ready with the request's <see cref="Schema"/>, for the pool, unless the pool was returned<br/>
      /// meanwhile.</summary>
      internal bool TryReserve(OwnedSqlInstance instance, PoolDatabase database, Ownership ownership)
      {
         Contract.State.Assert(database.SetUp.Schema.IsTheSameAs(Schema));
         if(ownership.PoolWithId(_poolId) is not {} pool) return false;
         var reserved = database.ReservedFor(pool, _reservationName, DateTime.UtcNow);
         ownership.Update(reserved);
         return Answered(new DatabaseReserved(reserved.Name, instance._instance.ConnectionStringFor(reserved.Name)));
      }

      protected override DatabaseReserved RefusalSaying(string why) => DatabaseReserved.Refused(why);
   }

   ///<summary>A pool's return of all its databases: each whose reservation hasn't ended is emptied, each whose has is retired, and the pool is<br/>
   /// forgotten, so that nothing reserves under its id again. Returning a pool the service doesn't know, as one returned before, changes nothing.</summary>
   sealed class ReturnRequest : Request<PoolReturned>
   {
      readonly Guid _poolId;

      internal ReturnRequest(Guid poolId, DateTime deadline) : base(deadline) => _poolId = poolId;

      internal override bool TryServe(OwnedSqlInstance instance, Ownership ownership)
      {
         if(ownership.PoolWithId(_poolId) is not {} pool) return Answered(PoolReturned.Accepted());
         var now = DateTime.UtcNow;
         foreach(var reserved in ownership.Databases.Where(it => it.State == PoolDatabaseState.Reserved && it.PoolId == _poolId).ToList())
            ownership.Update(reserved.ReservationHasEndedAt(now) ? reserved.Retired() : reserved.Returned());
         ownership.Forget(pool);
         return Answered(PoolReturned.Accepted());
      }

      protected override PoolReturned RefusalSaying(string why) => PoolReturned.Refused(why);
   }
}
