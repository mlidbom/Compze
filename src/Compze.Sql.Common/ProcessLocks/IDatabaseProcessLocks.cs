using Compze.Sql.Common._internal.ProcessLocks;
using Compze.Threading;

namespace Compze.Sql.Common.ProcessLocks;

///<summary>The process locks of one database: locks named within the database, each of which one holder at a time holds, whichever<br/>
/// process, on whichever machine, it is in. What a feature takes when its data in the database must be used by one process at a time,<br/>
/// such as an exactly-once endpoint's tables, or a memory image state store's.</summary>
///<remarks>A lock is held by a live holder, never leased for a time: by a database session of its own, which the server ends when the<br/>
/// holder's process dies or its connection breaks.<br/>
/// So no pause, however long, loses a live holder its lock, and a dead holder's lock is free at once, with no cleanup.<br/>
/// No lock is reentrant: a second take waits for the first hold like any other, even in the same process.</remarks>
///<remarks>Whoever takes a lock records who holds it, in the database's <see cref="DatabaseProcessLockHolderSchemaStrings.TableName"/> table,<br/>
/// as part of taking it: what <see cref="HolderOf"/> reads for one that is refused. The record is never cleared, so beside a freed lock it names<br/>
/// the last holder: it is read only when a take is refused, which means the lock is held. The lock, not the record, decides.</remarks>
public interface IDatabaseProcessLocks
{
   ///<summary>Takes the lock named <paramref name="lockName"/> for <paramref name="purpose"/> as soon as no other holder holds it, recording<br/>
   /// this process as its holder, and returns the hold, whose disposal releases it: or returns null if another holder still holds it when<br/>
   /// <paramref name="waitTimeout"/> has passed. <see cref="WaitTimeout.Zero"/> gives an immediate answer.<br/>
   /// <paramref name="onLostWhileHeld"/> reports the one way a held lock can be lost without being released: the database session<br/>
   /// holding it dying under a live holder, as when the database becomes unreachable from this process. Another process may then take it.</summary>
   ///<remarks>Takes no part in an ambient transaction: the lock is its own act.</remarks>
   IDatabaseProcessLockHold? TryTake(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld);

   ///<summary>As <see cref="TryTake(string,string,WaitTimeout,Action{Exception})"/>, running <paramref name="onTaken"/> on the same live session
   /// before handing out the hold. A new holder can therefore publish its ownership in the order the server grants the lock.</summary>
   IDatabaseProcessLockHold? TryTake(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, Action<DbConnection>? onTaken);

   ///<summary>As <see cref="TryTake(string,string,WaitTimeout,Action{Exception})"/>, holding no thread while it waits.</summary>
   Task<IDatabaseProcessLockHold?> TryTakeAsync(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld);

   ///<summary>As <see cref="TryTakeAsync"/>, asking the lock's holder to let go of it, should another hold it: while it waits, it holds the<br/>
   /// lock's asking lock, a lock of its own beside it, which a holder that watches for an ask finds with <see cref="WhoAsksForAsync"/>. What<br/>
   /// it came to, <see cref="AskingTake"/> tells: the hold, or whether and how long it asked before it was refused.<br/>
   /// <paramref name="cancellationToken"/> cancels the wait.</summary>
   ///<remarks>It asks only when another holds the lock as it begins. While another asks for the same lock, it waits for that ask to end<br/>
   /// before it asks, within the same <paramref name="waitTimeout"/>. Taking the asking lock records this process as its holder, for<br/>
   /// <paramref name="purpose"/> once the lock's holder lets go of it, which is what <see cref="WhoAsksForAsync"/> reads.</remarks>
   ///<remarks>The ask ends before this returns, however it ends: taken, refused, cancelled or failed. Before the hold is handed out, the server<br/>
   /// has released the asking lock, which ending its session alone does only once the server notices the session's end: a new holder that<br/>
   /// watches for an ask would otherwise find its own meanwhile, and let go to no one. Should ending the ask fail, the take hands out no hold,<br/>
   /// and throws away the session that took the lock too, throwing every failure.</remarks>
   ///<remarks>While it asks, a ping keeps the asking session alive, as it keeps a held lock's, so that what reaps idle sessions, such as a<br/>
   /// cloud database gateway, doesn't end the ask however long the wait: <paramref name="waitTimeout"/> may be minutes. Should the ping find<br/>
   /// the session dead, the server may still hold the ask, so the take hands out no hold either, and throws.</remarks>
   Task<AskingTake> TryTakeAskingItsHolderAsync(string lockName, string purpose, WaitTimeout waitTimeout, Action<Exception> onLostWhileHeld, CancellationToken cancellationToken);

   ///<summary>Who asks for the lock named <paramref name="lockName"/>, with <see cref="TryTakeAskingItsHolderAsync"/>: what it asks for it for,<br/>
   /// which process it is, on which machine, and since when. Null when none asks. Takes nothing, so it can be asked as often as a holder<br/>
   /// watches for an ask. <paramref name="cancellationToken"/> cuts it short, the opening of its connection and its statements included.</summary>
   Task<string?> WhoAsksForAsync(string lockName, CancellationToken cancellationToken);

   ///<summary>Takes the lock named <paramref name="lockName"/> for <paramref name="purpose"/>, as <see cref="TryTakeAsync"/> does, runs<br/>
   /// <paramref name="whileHeld"/> on the database session that holds it, then releases it: whether it ran, false when another holder still<br/>
   /// held the lock once <paramref name="waitTimeout"/> had passed. <paramref name="cancellationToken"/> cancels the wait. For work that<br/>
   /// must run while no one else holds the lock, and die with it: if the session dies, the lock is gone, and so is <paramref name="whileHeld"/>'s<br/>
   /// connection.</summary>
   ///<remarks><paramref name="whileHeld"/> has the session to itself: nothing else runs a command on it, such as a ping to keep it alive.<br/>
   /// The session enlists in no transaction, the ambient one included: <paramref name="whileHeld"/> begins its own on it. If<br/>
   /// <paramref name="whileHeld"/> throws, the lock is released as the session ends, and the exception comes out of this call.</remarks>
   Task<bool> TryRunHoldingAsync(string lockName, string purpose, WaitTimeout waitTimeout, Func<DbConnection, Task> whileHeld, CancellationToken cancellationToken);

   ///<summary>Who last recorded itself as the holder of the lock named <paramref name="lockName"/>: what it holds it for, which process it<br/>
   /// is, on which machine, and since when, such as <c>for running the endpoint Orders, by process 4242 (Orders.Host) on SERVER7, since<br/>
   /// 2026-11-26 10:15:00 +01:00</c>. Null if no holder has recorded itself, as when another took the lock this instant, or when the<br/>
   /// record is gone, as with a database emptied while the lock was held.</summary>
   string? HolderOf(string lockName);

   ///<summary>As <see cref="HolderOf"/>, holding no thread while it reads.</summary>
   Task<string?> HolderOfAsync(string lockName);

   ///<summary>The database the locks are in, and its server, as a connection to it names them, such as <c>Orders on server DBSERVER1</c>:<br/>
   /// for a refusal of a lock to name, so that whoever reads it can go straight to that server's live locks. Neither the connection<br/>
   /// string nor anything else of it, such as a password.</summary>
   string TheirDatabase();

   ///<summary>As <see cref="TheirDatabase"/>, holding no thread while it opens its connection.</summary>
   Task<string> TheirDatabaseAsync();
}
