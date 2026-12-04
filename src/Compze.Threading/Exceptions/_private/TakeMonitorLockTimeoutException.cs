namespace Compze.Threading.Exceptions._private;

///<summary>Thrown when an in-process monitor lock acquisition times out after <see cref="LockTimeout"/>.</summary>
class TakeMonitorLockTimeoutException(LockTimeout timeout, WaitTimeout stackTraceFetchTimeout, string operation)
   : TakeLockTimeoutException($"Timed out awaiting monitor lock after {timeout}{operation}. This likely indicates an in-memory deadlock.", stackTraceFetchTimeout);
