using System.Globalization;
using System.Transactions;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Threading.Tasks;
using Compze.Sql.Common._private.ProcessLocks;
using Compze.Threading;
using Holders = Compze.Sql.Common._internal.ProcessLocks.DatabaseProcessLockHolderSchemaStrings;

namespace Compze.Sql.Common._internal.ProcessLocks;

///<summary>The <see cref="IDatabaseProcessLocks"/> of a database on a server, SQL Server, PostgreSQL or MySQL: each lock is a session-scoped lock<br/>
/// of the server's own, held by a database session that the hold keeps (<see cref="DatabaseProcessLockSession"/>). What each engine does<br/>
/// its own way, its subclass says: the pool of the sessions that hold locks, and the commands that try to take a lock, release it and<br/>
/// record its holder.</summary>
///<remarks>The sessions that hold locks come from a driver pool of their own, which the server shows as <see cref="ApplicationNameOfTheSessionsThatHoldLocks"/>'s.<br/>
/// A pooled session outlives its connection's disposal, with whatever locks it holds, until the driver hands it out again. So a session goes<br/>
/// back to the pool only while it surely holds no lock: once its lock's release has succeeded, when every try on it was refused the<br/>
/// lock, or when it only read who holds or asks for a lock. Any other session is thrown away<br/>
/// (<see cref="ConnectionSource{TConnection,TSettings}.ThrowAway"/>), which ends it, releasing what it holds. A lock left held by a session in the pool would be refused to every other process, and taken again by whoever in this process<br/>
/// the driver next handed the session to, as the servers' session-scoped locks are reentrant on their session.</remarks>
///<remarks>A take that finds the lock held tries again every <see cref="PollInterval"/> on the same session, until it takes it or its wait has<br/>
/// passed, so a wait isn't fair: whoever tries first after a release takes the lock.</remarks>
///<remarks>The tries come in real time, and the wait passes on the locks' clock, the <see cref="TimeProvider"/> of their container: a test<br/>
/// that registers a fake clock ends a wait by advancing it. On a clock the test doesn't advance, a wait never ends, while a lock let go of is<br/>
/// still taken at the next try.</remarks>
abstract class DatabaseServerProcessLocks<TConnection, TSettings> : IDatabaseProcessLocks
   where TConnection : DbConnection
   where TSettings : DbConnectionStringBuilder, new()
{
   // ReSharper disable once StaticMemberInGenericType The same interval for every driver.
   static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);

   ///<summary>The name the database server shows for the sessions that hold the locks: each engine's subclass sets it on them.</summary>
   protected const string ApplicationNameOfTheSessionsThatHoldLocks = "Compze process locks";

   ///<summary>The source of the sessions that hold the locks: a driver pool of their own. The reads of who holds or asks for a lock run on<br/>
   /// its sessions too, never on the database's pool that units of work hold their transactions' connections from: a take can be refused<br/>
   /// inside a unit of work, as a memory image's first load is, and reading the holder for the refusal would wait for a second connection.</summary>
   readonly ConnectionSource<TConnection, TSettings> _sessionsThatHoldLocks;

   ///<summary>The clock that takes' waits pass on, and the holds' keepalives ping by: the <see cref="TimeProvider"/> of the locks' container.</summary>
   readonly TimeProvider _clock;

   ///<summary>The locks of a database, each held by a session of <paramref name="sessionsThatHoldLocks"/>, a driver pool of their own, named<br/>
   /// <see cref="ApplicationNameOfTheSessionsThatHoldLocks"/>, whose sessions enlist in no transaction, since a lock is its own act. A take's<br/>
   /// wait passes on <paramref name="clock"/>, and each hold pings its session on it.</summary>
   protected DatabaseServerProcessLocks(ConnectionSource<TConnection, TSettings> sessionsThatHoldLocks, TimeProvider clock)
   {
      _sessionsThatHoldLocks = sessionsThatHoldLocks;
      _clock = clock;
   }

   ///<summary>Whether the driver reports a command that a cancellation interrupted as this failure, such as a database error, rather than<br/>
   /// as an <see cref="OperationCanceledException"/>: a keepalive interrupted by the release, or a take interrupted by its caller's token.</summary>
   protected virtual bool IsCommandCancellation(Exception failure) => false;

   ///<summary>Creates the holder table, <see cref="Holders.TableName"/>, unless it exists: the engine's schema manager does, once.</summary>
   protected abstract void EnsureTheHolderTableExists();

   ///<summary>Sets up <paramref name="command"/>, on the session that is to hold the lock, to try to take the lock named<br/>
   /// <paramref name="lockName"/> without waiting: its scalar is 1 when it took the lock, and 0 when another session holds it.</summary>
   protected abstract void SetUpTheTry(DbCommand command, string lockName);

   ///<summary>Sets up <paramref name="command"/>, on the session that holds it, to release the lock named <paramref name="lockName"/>.</summary>
   protected abstract void SetUpTheRelease(DbCommand command, string lockName);

   ///<summary>Sets up <paramref name="command"/>, on a connection of the database's own pool, to test whether a session holds the lock named<br/>
   /// <paramref name="lockName"/>, taking nothing: its scalar is 1 when one does, and 0 when none does.</summary>
   protected abstract void SetUpTheTestOfWhetherHeld(DbCommand command, string lockName);

   ///<summary>The command that records <c>@Holder</c> as the holder of the lock named <c>@LockName</c> in the holder table, adding its row or<br/>
   /// changing it.</summary>
   protected abstract string RecordTheHolderSql { get; }

   const string ReadTheHolderSql = $"SELECT {Holders.Holder} FROM {Holders.TableName} WHERE {Holders.LockName} = @{Holders.LockName}";

   public IDatabaseProcessLockHold? TryTake(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld) =>
      TryTake(lockName, purpose, waitTimeout, onLostWhileHeld, onTaken: null);

   public IDatabaseProcessLockHold? TryTake(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<DbConnection>? onTaken)
   {
      DatabaseProcessLockHolder.AssertIsALockName(lockName);
      var holder = DatabaseProcessLockHolder.ThisProcessTakingItFor(purpose);
      EnsureTheHolderTableExists();
      var session = _sessionsThatHoldLocks.Open();
      var isHandedOut = false;
      var mayHoldTheLock = false;
      try
      {
         var waitBegan = _clock.GetTimestamp();
         while(!TriedToTake())
         {
            if(TimeLeftToWait(waitBegan, waitTimeout) is not {} timeLeft) return null;
            Thread.Sleep(timeLeft < PollInterval ? timeLeft : PollInterval);
         }

         //On the session that now holds the lock, before the hold is handed out: for whoever is refused the lock afterwards, the lock and
         //its recorded holder are one fact.
         using(var record = RecordTheHolderCommand(session, lockName, holder)) record.ExecuteNonQuery();
         onTaken?.Invoke(session);
         isHandedOut = true; //The hold owns the session now: it holds the lock by holding the session.
         return TheHoldOfTheLockOn(session, lockName, onLostWhileHeld);
      }
      finally
      {
         if(!isHandedOut)
         {
            if(mayHoldTheLock) _sessionsThatHoldLocks.ThrowAway(session);
            else session.Dispose();
         }
      }

      bool TriedToTake()
      {
         mayHoldTheLock = true; //Until the server answers that another session holds it.
         using var attempt = session.CreateCommand();
         SetUpTheTry(attempt, lockName);
         var taken = WasTaken(attempt.ExecuteScalar(), lockName);
         mayHoldTheLock = taken;
         return taken;
      }
   }

   public async Task<IDatabaseProcessLockHold?> TryTakeAsync(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld) =>
      await SessionThatTookTheLockAsync(lockName, purpose, waitTimeout, CancellationToken.None).caf() is {} session
         ? TheHoldOfTheLockOn(session, lockName, onLostWhileHeld)
         : null;

   public async Task<AskingTake> TryTakeAskingItsHolderAsync(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, CancellationToken cancellationToken)
   {
      var waitBegan = _clock.GetTimestamp();
      if(await SessionThatTookTheLockAsync(lockName, purpose, WaitTimeout.Zero, cancellationToken).caf() is {} free)
         return new AskingTake { Hold = TheHoldOfTheLockOn(free, lockName, onLostWhileHeld) };

      var askingLockName = AskingLockNameOf(lockName);
      if(await SessionThatTookTheLockAsync(askingLockName, $"{purpose}, once its holder lets go of it", TheRestOf(waitTimeout, waitBegan), cancellationToken).caf() is not {} asking)
         return AskingTake.RefusedWhileAnotherAsked;

      var askBegan = _clock.GetTimestamp();
      return await SessionThatTookTheLockOnceAskedAsync(asking, askingLockName, lockName, purpose, TheRestOf(waitTimeout, waitBegan), cancellationToken).caf() is {} taken
                ? new AskingTake { Hold = TheHoldOfTheLockOn(taken, lockName, onLostWhileHeld) }
                : AskingTake.RefusedOnceAsked(_clock.GetElapsedTime(askBegan));
   }

   ///<summary>A session that took the lock named <paramref name="lockName"/> while <paramref name="asking"/> held its asking lock, named<br/>
   /// <paramref name="askingLockName"/>: or null if the lock's holder still held it once <paramref name="waitTimeout"/> had passed. The ask is<br/>
   /// held as a lock is (<see cref="DatabaseProcessLockSession"/>), so a ping keeps its session alive however long the wait lasts: what reaps<br/>
   /// idle sessions, such as a cloud database gateway, would otherwise end it. However the wait ends, it ends the ask: it releases the asking<br/>
   /// lock, which the server has released once the release returns. Should the wait or the ask's end fail, or the ask's session die meanwhile,<br/>
   /// it throws away the session that took the lock too, if one did, and throws every failure: no hold is handed out while the ask may still<br/>
   /// be held.</summary>
   async Task<TConnection?> SessionThatTookTheLockOnceAskedAsync(TConnection asking, string askingLockName, string lockName, string purpose, WaitTimeout waitTimeout, CancellationToken cancellationToken)
   {
      Exception? theAsksSessionDied = null;
      TConnection? taken = null;
      var failures = new FailureGatherer();
      //The ask's hold releases the ask with a statement as it is disposed: ending the asking session alone releases it only once the server
      //notices the session's end. The outer run gathers what that disposal fails on, the inner what the wait fails on.
      await failures.RunAsync(async () =>
      {
         var ask = TheHoldOfTheLockOn(asking, askingLockName, sessionDeath => theAsksSessionDied = sessionDeath);
         await using(ask.caf()) await failures.RunAsync(async () => taken = await SessionThatTookTheLockAsync(lockName, purpose, waitTimeout, cancellationToken).caf()).caf();
      }).caf();
      if(theAsksSessionDied is {} howTheAsksSessionDied) failures.Add(TheAskMayStillBeHeld(howTheAsksSessionDied));
      if(failures.Count != 0 && taken is {} takenButNotHandedOut) await failures.RunAsync(() => _sessionsThatHoldLocks.ThrowAwayAsync(takenButNotHandedOut).AsTask()).caf();
      failures.ThrowIfAny($"Taking the database process lock \"{lockName}\" asking its holder to let go of it failed in several of its steps: waiting for the lock, ending the ask, and throwing away the session that took the lock.");
      return taken;

      InvalidOperationException TheAskMayStillBeHeld(Exception sessionDeath) =>
         new($"The database session that held this process's ask for the database process lock \"{lockName}\" died while it waited for the lock's holder to let go of it, so the server may hold the ask still. No hold is handed out while it may: holding the lock, this process would find its own ask, and let go of the lock to no one.", sessionDeath);
   }

   ///<remarks>On a session of the locks' own pool, outside any ambient transaction: the test and the read of the record hold no lock, so<br/>
   /// the session goes back to the pool holding none.</remarks>
   public async Task<string?> WhoAsksForAsync(string lockName, CancellationToken cancellationToken)
   {
      var askingLockName = AskingLockNameOf(lockName);
      DatabaseProcessLockHolder.AssertIsALockName(askingLockName);
      EnsureTheHolderTableExists();
      return await TransactionScopeBX.SuppressAmbientAsync(async () =>
      {
         var session = await _sessionsThatHoldLocks.OpenAsync(cancellationToken).caf();
         await using(session.caf())
         {
            if(!await IsHeldAsync(session, askingLockName, cancellationToken).caf()) return null;
            return await HolderOfAsync(session, askingLockName, cancellationToken).caf()
                ?? "by a process that hasn't recorded itself as the asker: either it asked for it this instant, or its record is gone, "
                 + "as when the database was emptied while the process asked, such as by a pool that emptied the database while a test still used it";
         }
      }).caf();
   }

   ///<summary>The name of the asking lock of the lock named <paramref name="lockName"/>: see <see cref="IDatabaseProcessLocks.TryTakeAskingItsHolderAsync"/>.</summary>
   static string AskingLockNameOf(string lockName) => $"Asking for {lockName}";

   ///<summary>Whether a session holds the lock named <paramref name="lockName"/>, as <paramref name="session"/>, a connection of the database's<br/>
   /// own pool, finds by testing it, which takes nothing. <paramref name="cancellationToken"/> cuts the test short.</summary>
   async Task<bool> IsHeldAsync(TConnection session, string lockName, CancellationToken cancellationToken)
   {
      var test = session.CreateCommand();
      await using(test.caf())
      {
         SetUpTheTestOfWhetherHeld(test, lockName);
         var answer = await test.ExecuteScalarAsync(cancellationToken).caf();
         return answer is null or DBNull
                   ? throw FailedToAnswer()
                   : Convert.ToInt64(answer, CultureInfo.InvariantCulture) switch
                   {
                      1 => true,
                      0 => false,
                      _ => throw FailedToAnswer()
                   };

         InvalidOperationException FailedToAnswer() => new($"Testing whether a session holds the database process lock \"{lockName}\" failed instead of answering: it returned {answer ?? "null"}.");
      }
   }

   ///<remarks>The session is never given back to its driver pool, as <paramref name="whileHeld"/> may leave anything on it, such as a<br/>
   /// setting, a temporary table or a lock of its own: it is thrown away. Should <paramref name="whileHeld"/> throw, the session's end<br/>
   /// releases the lock, as the release itself might fail on what <paramref name="whileHeld"/> left behind.</remarks>
   public async Task<bool> TryRunHoldingAsync(string lockName, string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> whileHeld, CancellationToken cancellationToken)
   {
      if(await SessionThatTookTheLockAsync(lockName, purpose, waitTimeout, cancellationToken).caf() is not {} session) return false;
      try
      {
         await whileHeld(session).caf();
         await ReleaseAsync(session, lockName).caf();
         return true;
      }
      finally
      {
         await _sessionsThatHoldLocks.ThrowAwayAsync(session).caf();
      }
   }

   ///<summary>A session of the sessions that hold locks that has taken the lock named <paramref name="lockName"/> for <paramref name="purpose"/>,<br/>
   /// and recorded this process as its holder: or null if another holder still holds it when <paramref name="waitTimeout"/> has passed.<br/>
   /// <paramref name="cancellationToken"/> cancels the wait.</summary>
   async Task<TConnection?> SessionThatTookTheLockAsync(string lockName, string purpose, WaitTimeout waitTimeout, CancellationToken cancellationToken)
   {
      DatabaseProcessLockHolder.AssertIsALockName(lockName);
      var holder = DatabaseProcessLockHolder.ThisProcessTakingItFor(purpose);
      EnsureTheHolderTableExists();
      var session = await _sessionsThatHoldLocks.OpenAsync(cancellationToken).caf();
      var isHandedOut = false;
      var mayHoldTheLock = false;
      try
      {
         var waitBegan = _clock.GetTimestamp();
         while(!await TriedToTakeAsync().caf())
         {
            if(TimeLeftToWait(waitBegan, waitTimeout) is not {} timeLeft) return null;
            await Task.Delay(timeLeft < PollInterval ? timeLeft : PollInterval, cancellationToken).caf();
         }

         //On the session that now holds the lock, before it is handed out: for whoever is refused the lock afterwards, the lock and its
         //recorded holder are one fact.
         var record = RecordTheHolderCommand(session, lockName, holder);
         await using(record.caf()) await record.ExecuteNonQueryAsync(cancellationToken).caf();
         isHandedOut = true; //The caller owns the session now: it holds the lock by holding the session.
         return session;
      }
      catch(Exception failure) when(cancellationToken.IsCancellationRequested && IsCommandCancellation(failure))
      {
         //SqlClient reports a command that cancellationToken interrupted as a database error, or as an invalid operation before it sends
         //the command, not as a cancellation.
         throw new OperationCanceledException(failure.Message, failure, cancellationToken);
      }
      finally
      {
         if(!isHandedOut)
         {
            if(mayHoldTheLock) await _sessionsThatHoldLocks.ThrowAwayAsync(session).caf();
            else await session.DisposeAsync().caf();
         }
      }

      async Task<bool> TriedToTakeAsync()
      {
         mayHoldTheLock = true; //Until the server answers that another session holds it.
         var attempt = session.CreateCommand();
         await using(attempt.caf())
         {
            SetUpTheTry(attempt, lockName);
            var taken = WasTaken(await attempt.ExecuteScalarAsync(cancellationToken).caf(), lockName);
            mayHoldTheLock = taken;
            return taken;
         }
      }
   }

   ///<summary>Releases the lock named <paramref name="lockName"/>, which <paramref name="session"/> holds.</summary>
   async Task ReleaseAsync(TConnection session, string lockName)
   {
      var release = session.CreateCommand();
      await using(release.caf())
      {
         SetUpTheRelease(release, lockName);
         await release.ExecuteNonQueryAsync().caf();
      }
   }

   ///<summary>The hold of the lock named <paramref name="lockName"/>, which <paramref name="session"/> has taken.</summary>
   DatabaseProcessLockSession TheHoldOfTheLockOn(TConnection session, string lockName, Action<Exception> onLostWhileHeld) =>
      new(session, lockName, release => SetUpTheRelease(release, lockName), () => _sessionsThatHoldLocks.ThrowAway(session), IsCommandCancellation, onLostWhileHeld, _clock);

   ///<remarks>On a session of the locks' own pool, outside any ambient transaction: reading the record holds no lock, so the session goes<br/>
   /// back to the pool holding none.</remarks>
   public string? HolderOf(string lockName)
   {
      EnsureTheHolderTableExists();
      return TransactionScopeBX.Execute(() =>
      {
         using var session = _sessionsThatHoldLocks.Open();
         using var read = session.CreateCommand();
         read.CommandText = ReadTheHolderSql;
         AddParameter(read, Holders.LockName, lockName);
         return read.ExecuteScalar() as string;
      }, TransactionScopeOption.Suppress);
   }

   ///<remarks>On a session of the locks' own pool, outside any ambient transaction: reading the record holds no lock, so the session goes<br/>
   /// back to the pool holding none.</remarks>
   public async Task<string?> HolderOfAsync(string lockName)
   {
      EnsureTheHolderTableExists();
      return await TransactionScopeBX.SuppressAmbientAsync(async () =>
      {
         var session = await _sessionsThatHoldLocks.OpenAsync(CancellationToken.None).caf();
         await using(session.caf()) return await HolderOfAsync(session, lockName, CancellationToken.None).caf();
      }).caf();
   }

   ///<remarks>On a session of the locks' own pool, outside any ambient transaction, as <see cref="HolderOf"/> reads: a take can be refused<br/>
   /// inside a unit of work.</remarks>
   public string TheirDatabase() =>
      TransactionScopeBX.Execute(() =>
      {
         using var session = _sessionsThatHoldLocks.Open();
         return DatabaseOf(session);
      }, TransactionScopeOption.Suppress);

   ///<remarks>On a session of the locks' own pool, outside any ambient transaction, as <see cref="HolderOfAsync(string)"/> reads.</remarks>
   public async Task<string> TheirDatabaseAsync() =>
      await TransactionScopeBX.SuppressAmbientAsync(async () =>
      {
         var session = await _sessionsThatHoldLocks.OpenAsync(CancellationToken.None).caf();
         await using(session.caf()) return DatabaseOf(session);
      }).caf();

   ///<summary>The database <paramref name="session"/> is connected to, and its server, as the session names them: see <see cref="TheirDatabase"/>.</summary>
   static string DatabaseOf(TConnection session) => $"{session.Database} on server {session.DataSource}";

   ///<summary>The holder of the lock named <paramref name="lockName"/>, as the holder table records it, read on <paramref name="session"/>.<br/>
   /// <paramref name="cancellationToken"/> cuts the read short.</summary>
   static async Task<string?> HolderOfAsync(TConnection session, string lockName, CancellationToken cancellationToken)
   {
      var read = session.CreateCommand();
      await using(read.caf())
      {
         read.CommandText = ReadTheHolderSql;
         AddParameter(read, Holders.LockName, lockName);
         return await read.ExecuteScalarAsync(cancellationToken).caf() as string;
      }
   }

   DbCommand RecordTheHolderCommand(DbConnection session, string lockName, string holder)
   {
      var command = session.CreateCommand();
      AddParameter(command, Holders.LockName, lockName);
      AddParameter(command, Holders.Holder, holder);
      return command.SetCommandText(RecordTheHolderSql);
   }

   ///<summary>Adds the parameter <paramref name="name"/> to <paramref name="command"/>, with the value <paramref name="value"/>.</summary>
   protected static void AddParameter(DbCommand command, string name, object value)
   {
      var parameter = command.CreateParameter();
      parameter.ParameterName = name;
      parameter.Value = value;
      command.Parameters.Add(parameter);
   }

   ///<summary>Whether <paramref name="answer"/>, the scalar of a try, says it took the lock: 1, or 0 for a lock another session holds. Any<br/>
   /// other answer means the server failed to even try, and a refusal naming another holder would lie, so it fails as what it is.</summary>
   static bool WasTaken(object? answer, string lockName)
   {
      return answer is null or DBNull
                ? throw FailedToAnswer()
                : Convert.ToInt64(answer, CultureInfo.InvariantCulture) switch
                {
                   1 => true,
                   0 => false,
                   _ => throw FailedToAnswer()
                };

      InvalidOperationException FailedToAnswer() => new($"Trying to take the database process lock \"{lockName}\" failed instead of answering: it returned {answer ?? "null"}.");
   }

   ///<summary>How much longer a take whose wait began at <paramref name="waitBegan"/>, a timestamp of the locks' clock, may wait, at most a<br/>
   /// <see cref="PollInterval"/> for an infinite <paramref name="waitTimeout"/>: null when it has waited all it may.</summary>
   TimeSpan? TimeLeftToWait(long waitBegan, WaitTimeout waitTimeout)
   {
      if(waitTimeout.IsInfinite) return PollInterval;
      var timeLeft = waitTimeout.Value - _clock.GetElapsedTime(waitBegan);
      return timeLeft > TimeSpan.Zero ? timeLeft : null;
   }

   ///<summary>What is left of <paramref name="waitTimeout"/> since <paramref name="waitBegan"/>, a timestamp of the locks' clock: none once it<br/>
   /// has all passed.</summary>
   WaitTimeout TheRestOf(WaitTimeout waitTimeout, long waitBegan)
   {
      if(waitTimeout.IsInfinite) return waitTimeout;
      var rest = waitTimeout.Value - _clock.GetElapsedTime(waitBegan);
      return rest > TimeSpan.Zero ? new WaitTimeout(rest) : WaitTimeout.Zero;
   }
}
