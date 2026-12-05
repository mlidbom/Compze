# Synchronous threading operations with every thread-pool worker held

Each specification runs its synchronous operation through `EveryThreadPoolThreadHeld` in the nonparallel collection. When an operation needs another actor to make progress, that actor uses a dedicated thread. A condition wait observes a false predicate before the other actor makes it true or cancels it. `EveryThreadPoolThreadHeldNamespacePolicy` checks the namespace and that each specification reaches the pool hold.

Run this checklist with `C-Test -Filter 'FullyQualifiedName~Compze.Threading.Specifications.WithEveryThreadPoolThreadHeld.'`.

| Surface | Synchronous operations | Implementations exercised |
|---|---|---|
| `ICriticalSection` | `TakeLock` and release under contention, `Locked` returning a value or running an action | Monitor, local mutex, global mutex |
| `IAwaitableCriticalSection` | Take and release a contended read/update lock, `Read`, `Update`, `TakeReadLockWhen`, `TryTakeReadLockWhen`, `TakeUpdateLockWhen`, `TryTakeUpdateLockWhen`, `ReadWhen`, `TryReadWhen`, `UpdateWhen`, `TryUpdateWhen` | Awaitable monitor, awaitable mutex |
| `IAwaitableCriticalSection.TryAwait` | After the waiter evaluates a false condition, another thread updates it. The waiter returns while every pool worker is still held. Cancellation by token and interruption by another thread also release the waiter. | Both awaitable critical sections, crossed with the two cancellation mechanisms in the cancellation specification |
| `IMutex` and `IAwaitableMutex` | Open and dispose the mutex. `IMutex.TryTakeLock` also acquires a free mutex. | Both scopes of `IMutex`, and `IAwaitableMutex` over a file |
| `IShared<T>` | `Locked` runs an action and returns a function’s result, including after contention | Thread-shared, local and global process-shared |
| `IAwaitableShared<T>` | `Read`, `Update`, `ReadWhen`, `TryReadWhen`, `UpdateWhen`, `TryUpdateWhen`, `Await`, `TryAwait`, cancellation of a pending wait | Thread-shared, awaitable process-shared, interprocess object |
| `IProcessShared<T>` and `IAwaitableProcessShared<T>` | Construct and dispose a shared value | Both process-shared scopes, plus an awaitable process-shared value and an interprocess object on the awaitable matrix |
| `IInterprocessObject<T>` | Open and dispose, `Delete`, `ReplaceIfUnreadable` | Its one factory, over a file |
| `IProcessLock` and `IProcessLockHold` | `Take` waits for release, `TryTake` while held, release and reacquire, read the holder’s description | The platform’s public factory on Windows and Unix |
| `IThreadGate` and `IThreadGateVisitor` | Open, close, pass, cancel a queued visitor, admit one visitor, wait for a predicate, closed state, queue length and pass count, exclusive access, post-pass actions and transaction failure | Thread gate |
| `IGatedCodeSection` | Open, execute, execute with exclusive access, let a caller reach the exit or pass through both gates | Gated code section |
| `TaskCE.RunOnDedicatedThreadAsync` | Run an action and obtain a function’s result while pool workers are held | Dedicated thread |
| `TestingTaskRunner` | Start a synchronous actor, dispose while an actor finishes, report failure or cancellation, enforce the runner’s timeout | Dedicated actors, including a failure that occurs after disposal begins |
| `IAsyncLockCE` and `IThrowOnReentrancyAsyncLock` | `Locked` waits for an independent flow to release its hold | Each public interface’s own implementation |
| `LazyCE<T>` and `RunOnce` | Read while another thread creates the value, identify the first call, wait while another thread runs the action | Each concrete type |

The runner’s 50 ms disposal timeout originally stalled for the entire 10-second pool hold. It returned immediately when workers were released. Synchronous disposal now waits for the individual actor tasks against one timeout budget. An async actor whose own work requires a worker can still need that worker to finish. The synchronous disposal timeout can expire independently.
