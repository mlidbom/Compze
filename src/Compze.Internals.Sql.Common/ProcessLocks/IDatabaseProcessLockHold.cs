namespace Compze.Internals.Sql.Common.ProcessLocks;

///<summary>A held lock of <see cref="IDatabaseProcessLocks"/>. Disposing it releases the lock, and returns once the database has released<br/>
/// it, so that the lock's next holder can take it at once. Disposing it again does nothing.</summary>
public interface IDatabaseProcessLockHold : IAsyncDisposable;
