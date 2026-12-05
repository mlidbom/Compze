using System.Diagnostics;
using Compze.DbPool._internal;
using Compze.DbPool.ServiceClient._internal.Protocol;
using Compze.DbPool.ServiceClient._internal;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Typermedia.Client;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.DbPool.ServiceClient._private;

///<summary>The <see cref="IDatabaseLender"/> of a <see cref="DbPool"/> that reserves its databases from the DbPool service: the service<br/>
/// lends databases it has emptied already, and empties them again, in the background, once the pool returns them.</summary>
sealed class DbPoolServiceLender : IDatabaseLender
{
   static readonly WaitTimeout WaitForAnotherCallOpeningThePool = new(TimeSpan.FromMinutes(2));

   readonly DbPoolServiceConnection _service;
   readonly SqlEngine _engine;
   readonly TimeSpan _reservationLength;
   readonly Action<string> _clearDriverPools;
   readonly Action<string, IReadOnlyList<string>> _setUpTheSchema;
   readonly IAwaitableThreadShared<PoolAtTheService> _pool = IAwaitableThreadShared.New(new PoolAtTheService());

   internal DbPoolServiceLender(DbPoolServiceConnection service, SqlEngine engine, TimeSpan reservationLength, Action<string> clearDriverPools,
                                Action<string, IReadOnlyList<string>> setUpTheSchema)
   {
      _service = service;
      _engine = engine;
      _reservationLength = reservationLength;
      _clearDriverPools = clearDriverPools;
      _setUpTheSchema = setUpTheSchema;
   }

   ///<summary>Reserves a database for <paramref name="reservationName"/>, set up with <paramref name="schema"/>: by the service, else, by a service<br/>
   /// that predates <see cref="ReserveDatabaseWithSchema"/>, empty, and set up here.</summary>
   public LentDatabase Lend(string reservationName, DatabaseSchema schema, ILogger log, CancellationToken cancellationToken)
   {
      var poolId = OpenedPoolId(cancellationToken);
      if(schema == DatabaseSchema.None) return Lent(_service.Post(new ReserveDatabase(_engine, poolId, reservationName), cancellationToken), reservationName);
      try
      {
         return Lent(_service.Post(new ReserveDatabaseWithSchema(_engine, poolId, reservationName, schema.Statements), cancellationToken), reservationName);
      }
      catch(NoHandlerForTypermediaTypeException) //How a service that predates ReserveDatabaseWithSchema tells it: it doesn't advertise the tommand.
      {
         return SetUpHere(Lent(_service.Post(new ReserveDatabase(_engine, poolId, reservationName), cancellationToken), reservationName), schema);
      }
   }

   ///<summary><see cref="Lend"/>, for a caller that awaits it.</summary>
   public async Task<LentDatabase> LendAsync(string reservationName, DatabaseSchema schema, ILogger log, CancellationToken cancellationToken)
   {
      var poolId = await OpenedPoolIdAsync(cancellationToken).caf();
      if(schema == DatabaseSchema.None) return Lent(await _service.PostAsync(new ReserveDatabase(_engine, poolId, reservationName), cancellationToken).caf(), reservationName);
      try
      {
         return Lent(await _service.PostAsync(new ReserveDatabaseWithSchema(_engine, poolId, reservationName, schema.Statements), cancellationToken).caf(), reservationName);
      }
      catch(NoHandlerForTypermediaTypeException) //How a service that predates ReserveDatabaseWithSchema tells it: it doesn't advertise the tommand.
      {
         return SetUpHere(Lent(await _service.PostAsync(new ReserveDatabase(_engine, poolId, reservationName), cancellationToken).caf(), reservationName), schema);
      }
   }

   LentDatabase Lent(DatabaseReserved reserved, string reservationName)
   {
      _pool.Update(it => it.Lent.Add(new DatabaseLent(reserved, reservationName)));
      return new LentDatabase(reserved.DatabaseName, reserved.ConnectionString);
   }

   ///<summary>Creates the tables of <paramref name="schema"/> in the empty database <paramref name="lent"/> that a DbPool service of version 0.3.5<br/>
   /// or older lent, synchronously, as a schema manager creates its tables at a database's first use.</summary>
   LentDatabase SetUpHere(LentDatabase lent, DatabaseSchema schema)
   {
      //todo: (dbpool-service, 2026-12-04) Remove, with the set-up each engine's registrar passes for it, once the DbPool services on this
      //   machine and threadripper run a version that handles ReserveDatabaseWithSchema, the first after 0.3.5: they are what this serves.
      _setUpTheSchema(lent.ConnectionString, schema.Statements);
      return lent;
   }

   ///<summary>The identity of this pool at the service, which the first call opens the pool for, while the others wait for it.</summary>
   Guid OpenedPoolId(CancellationToken cancellationToken)
   {
      var (poolId, thisCallOpensIt) = _pool.UpdateWhen(it => !it.IsBeingOpened,
                                                       it => it.Id is {} id ? (id, false) : (Guid.Empty, it.IsBeingOpened = true),
                                                       cancellationToken, timeout: WaitForAnotherCallOpeningThePool);
      if(!thisCallOpensIt) return poolId;

      Guid? opened = null;
      try
      {
         opened = _service.Post(new OpenPool(_engine, _reservationLength), cancellationToken).PoolId;
         return opened.Value;
      }
      finally
      {
         _pool.Update(it => it.Opened(opened));
      }
   }

   ///<summary><see cref="OpenedPoolId"/>, awaiting the call that opens the pool, and the service.</summary>
   async Task<Guid> OpenedPoolIdAsync(CancellationToken cancellationToken)
   {
      var (poolId, thisCallOpensIt) = await _pool.UpdateWhenAsync(it => !it.IsBeingOpened,
                                                                  it => it.Id is {} id ? (id, false) : (Guid.Empty, it.IsBeingOpened = true),
                                                                  cancellationToken, timeout: WaitForAnotherCallOpeningThePool).caf();
      if(!thisCallOpensIt) return poolId;

      Guid? opened = null;
      try
      {
         opened = (await _service.PostAsync(new OpenPool(_engine, _reservationLength), cancellationToken).caf()).PoolId;
         return opened.Value;
      }
      finally
      {
         _pool.Update(it => it.Opened(opened));
      }
   }

   public void TakeBackEverythingLent()
   {
      var (poolId, lent) = _pool.Read(it => (it.Id, it.Lent.ToList()));
      if(poolId is not {} id) return;
      //todo: (compze-owner-rep, 2026-12-04) Keeping the process's connections to a returned database, for its next borrower in the
      //   process to reuse (2bc7702a0 and 7e9c4ad16, reverted in f67b0d6b6), comes back as a change of its own: bounded so that database
      //   servers at their default connection limits suffice, which CI's (100 on PostgreSQL, 151 on MySQL) did not, proven in CI first,
      //   and with a specification that runs against a server at its default limit, or one set low on purpose, so it can't regress silently.
      lent.ForEach(database => _clearDriverPools(database.ConnectionString));
      _service.Post(new ReturnPool(_engine, id), CancellationToken.None);
      var heldPastTheirReservations = lent.Where(database => database.HeldFor > _reservationLength).ToList();
      if(heldPastTheirReservations.Count != 0)
         throw new DatabaseHeldPastItsReservationException([..heldPastTheirReservations.Select(it => it.HeldPastItsEnd())], _reservationLength);
   }

   ///<summary>Nothing to release: the connection to the service is the process's.</summary>
   public void Dispose() {}

   ///<summary>The pool as the service knows it: its identity once opened, and the databases lent to it.</summary>
   sealed class PoolAtTheService
   {
      internal Guid? Id { get; private set; }
      internal bool IsBeingOpened { get; set; }
      internal List<DatabaseLent> Lent { get; } = [];

      internal void Opened(Guid? id)
      {
         Id = id;
         IsBeingOpened = false;
      }
   }

   ///<summary>A database the service lent the pool, and how long the pool has held it: from when the service's answer arrived, which is no<br/>
   /// earlier than the service's grant, so a pool may hold a database a few milliseconds longer than it says.</summary>
   sealed class DatabaseLent
   {
      readonly string _databaseName;
      readonly string _reservationName;
      readonly Stopwatch _heldFor = Stopwatch.StartNew();

      internal DatabaseLent(DatabaseReserved reserved, string reservationName)
      {
         _databaseName = reserved.DatabaseName;
         ConnectionString = reserved.ConnectionString;
         _reservationName = reservationName;
      }

      internal string ConnectionString { get; }
      internal TimeSpan HeldFor => _heldFor.Elapsed;
      internal ReservationHeldPastItsEnd HeldPastItsEnd() => new(_databaseName, _reservationName, HeldFor);
   }
}
