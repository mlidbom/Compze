using Compze.DbPool.ServiceClient._internal.Protocol;

namespace Compze.DbPool.Service._private.Instances;

sealed partial class OwnedSqlInstance
{
   ///<summary>A piece of the work of an <see cref="OwnedSqlInstance"/>, which it does one at a time.</summary>
   abstract class Work;

   ///<summary>Each second: take the lock if the service doesn't hold it, retire the databases whose reservations ended, drop the retired<br/>
   /// ones nobody is connected to, and refuse the requests that have waited too long.</summary>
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

   ///<summary>The outcome of checking the tables of the databases set up with tables that <see cref="ForRequest"/> returned, under the ownership<br/>
   /// <see cref="Epoch"/>.</summary>
   sealed class ReturnedDatabasesChecked : Work
   {
      internal ReturnedDatabasesChecked(ReturnRequest forRequest, int epoch, IReadOnlyList<TablesOfAReturnedDatabase> databases)
      {
         ForRequest = forRequest;
         Epoch = epoch;
         Databases = databases;
      }

      internal ReturnedDatabasesChecked(ReturnRequest forRequest, int epoch, Exception failure)
      {
         ForRequest = forRequest;
         Epoch = epoch;
         Databases = [];
         Failure = failure;
      }

      internal ReturnRequest ForRequest { get; }
      internal int Epoch { get; }

      ///<summary>Each database checked, and how its tables changed: none when the check failed.</summary>
      internal IReadOnlyList<TablesOfAReturnedDatabase> Databases { get; }

      ///<summary>What checking them failed with, or null when it succeeded.</summary>
      internal Exception? Failure { get; }
   }

   ///<summary>The outcome of emptying a returned database whose tables are as it was set up, under the ownership <see cref="Epoch"/>: its rows<br/>
   /// deleted and its tables kept.</summary>
   sealed class DatabaseEmptied : Work
   {
      internal DatabaseEmptied(long databaseId, int epoch, Exception? failure = null)
      {
         DatabaseId = databaseId;
         Epoch = epoch;
         Failure = failure;
      }

      internal long DatabaseId { get; }
      internal int Epoch { get; }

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

   ///<summary>A request of a pool, which waits until the service has served it or refused it, or until its <see cref="Deadline"/>.</summary>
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

   ///<summary>A pool's request to be opened under the identity it chose: opening one that is open already, as after an answer that was lost,<br/>
   /// opens nothing more.</summary>
   sealed class OpenPoolRequest : Request<PoolOpened>
   {
      readonly Guid _poolId;
      readonly TimeSpan _reservationLength;

      internal OpenPoolRequest(Guid poolId, TimeSpan reservationLength, DateTime deadline) : base(deadline)
      {
         _poolId = poolId;
         _reservationLength = reservationLength;
      }

      internal override bool TryServe(OwnedSqlInstance instance, Ownership ownership)
      {
         if(ownership.PoolWithId(_poolId) == null) ownership.Add(new Pool(_poolId, _reservationLength, DateTime.UtcNow));
         return Answered(PoolOpened.Opened());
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
         if(ownership.DatabaseReservedFor(_poolId, _reservationName) is {} reserved) return Answered(DatabaseReserved.Reserved(reserved.Name, instance._instance.ConnectionStringFor(reserved.Name)));
         if(ownership.ReadyDatabaseSetUpWith(Schema) is {} ready) return TryReserve(instance, ready, ownership);
         if(!IsPreparingADatabase) IsPreparingADatabase = instance.TryToStartPreparingADatabaseFor(this, ownership);
         return false;
      }

      ///<summary>Reserves <paramref name="database"/>, ready with the request's <see cref="Schema"/>, for the pool, unless the pool was returned<br/>
      /// meanwhile.</summary>
      internal bool TryReserve(OwnedSqlInstance instance, PoolDatabase database, Ownership ownership)
      {
         if(!database.SetUp.Schema.IsTheSameAs(Schema)) throw new InvalidOperationException($"{database} is set up with {database.SetUp.Schema}, not the {Schema} it is reserved with.");
         if(ownership.PoolWithId(_poolId) is not {} pool) return false;
         var reserved = database.ReservedFor(pool, _reservationName, DateTime.UtcNow);
         ownership.Update(reserved);
         return Answered(DatabaseReserved.Reserved(reserved.Name, instance._instance.ConnectionStringFor(reserved.Name)));
      }

      protected override DatabaseReserved RefusalSaying(string why) => DatabaseReserved.Refused(why);
   }

   ///<summary>A pool's return of all its databases: each whose reservation hasn't ended is taken back, each whose has is retired, and the pool<br/>
   /// is forgotten, so that nothing reserves under its id again. Returning a pool the service doesn't know, as one returned before, changes<br/>
   /// nothing.</summary>
   ///<remarks>A database set up with tables must come back with them, as they were set up: the answer waits for the check of each such database,<br/>
   /// and refuses the return, naming the changes, when a test changed them. That test broke the contract of the schema its pool declared, and<br/>
   /// a reset would leave its test project slower than it could be with no one knowing why. The service resets such a database to no tables.</remarks>
   sealed class ReturnRequest : Request<PoolReturned>
   {
      readonly Guid _poolId;

      internal ReturnRequest(Guid poolId, DateTime deadline) : base(deadline) => _poolId = poolId;

      ///<summary>The databases set up with tables that it returned, as they were while reserved, whose check the answer waits for: null until the<br/>
      /// service has served it.</summary>
      internal IReadOnlyList<PoolDatabase>? DatabasesBeingChecked { get; private set; }

      internal override bool TryServe(OwnedSqlInstance instance, Ownership ownership)
      {
         if(DatabasesBeingChecked != null) return false;
         if(ownership.PoolWithId(_poolId) is not {} pool) return Answered(PoolReturned.Accepted());
         var now = DateTime.UtcNow;
         var setUpWithTables = new List<PoolDatabase>();
         foreach(var reserved in ownership.Databases.Where(it => it.State == PoolDatabaseState.Reserved && it.PoolId == _poolId).ToList())
         {
            var takenBack = reserved.ReservationHasEndedAt(now) ? reserved.Retired() : reserved.Returned();
            ownership.Update(takenBack);
            if(takenBack.State == PoolDatabaseState.BeingChecked) setUpWithTables.Add(reserved);
         }

         ownership.Forget(pool);
         if(setUpWithTables.Count == 0) return Answered(PoolReturned.Accepted());
         DatabasesBeingChecked = setUpWithTables;
         instance.StartChecking(this, setUpWithTables, ownership);
         return false;
      }

      ///<summary>Answers with what the check of the databases it returned found: refused when a test changed the tables of any.</summary>
      internal void AnswerWith(IReadOnlyList<TablesOfAReturnedDatabase> databases)
      {
         var changed = databases.Where(it => !it.AreAsSetUp).ToList();
         Answered(changed.Count == 0 ? PoolReturned.Accepted() : PoolReturned.Refused(WhyChangedTablesAreRefused(changed)));
      }

      ///<summary>Accepts the return with no check of the tables: the check failed, which the service logged, or the ownership it was under was lost,<br/>
      /// and the ownership taken since resets every database it found.</summary>
      internal void AcceptUnchecked() => Answered(PoolReturned.Accepted());

      static string WhyChangedTablesAreRefused(IReadOnlyList<TablesOfAReturnedDatabase> changed) =>
         $"A test changed the tables the service set up, as its pool declared them, in {string.Join(", and in ", changed)}. A database lent with its tables must come back with them, empty or not, and the service reset these to no tables. A test that changes the tables of its database needs a pool that leaves the schemas to the databases' users: TestDatabaseSchemas.CreatedByTheirUsers.";

      protected override PoolReturned RefusalSaying(string why) => PoolReturned.Refused(why);
   }
}
