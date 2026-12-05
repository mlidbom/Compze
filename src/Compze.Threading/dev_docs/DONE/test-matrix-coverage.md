# Threading specification coverage

The matrix row selects the public factory a consumer would use. The specification then exercises the public interface that owns the guarantee. The interprocess specifications live in `test/Compze.Threading.Specifications` alongside their in-process counterparts.

## Lock contracts

| Public contract | Matrix and factory | What runs on its rows |
|---|---|---|
| `ICriticalSection` | `ICriticalSectionMatrixAttribute.Factory<TTest>` creates `IMonitor.New`, `IMutex.Local` and `IMutex.Global` | `Locked`, `TakeLock`, mutual exclusion, reentrancy, timeout diagnostics and thread interruption. `ICriticalSectionCancellationMatrixAttribute` also varies the cancellation mechanism. |
| `IAwaitableCriticalSection` | `IAwaitableCriticalSectionMatrixAttribute.Factory<TTest>` creates `IAwaitableMonitor.New`, `IAwaitableMutex.Local` and `IAwaitableMutex.Global` | Read and update locks, condition waits, async waits, notification, timeouts, cancellation and thread interruption. `IAwaitableCriticalSectionCancellationMatrixAttribute` also varies the cancellation mechanism. |
| `ICriticalSectionInfo` | Both critical-section matrices above | Both interfaces inherit the same `LockTimeout` and `ContentionCount` properties. Their specifications cover all six factory paths, using each interface’s own acquisition API to cause contention. There is no separate diagnostics matrix. |
| `ILock`, `IReadLock`, `IUpdateLock` | The critical-section matrices that return the holds | Disposing a hold releases its level. Releasing an update lock wakes condition waiters. Releasing a read lock leaves them waiting. These holds have no independent factory or matrix. |
| `IMutex` and `IAwaitableMutex` | `NamedMutexMatrixAttribute` varies the public mutex API and `MutexScope`. `MutexScopeMatrixAttribute` varies local/global for `IMutex.TryTakeLock`. | Scoped names, rejection of a backslash, same-name exclusion, disposal, abandonment with and without a callback, propagation of a callback failure and release afterwards. The global rows also check exclusion against a .NET mutex open to every user and session. |

A caller can open another instance of a system mutex, and a thread can die holding it. `Async_condition_waits.On_an_IAwaitableMutex` therefore exercises inter-instance notification and abandoned-holder detection on both mutex rows. An in-process monitor has no corresponding scenario. The allocation specifications in `IMonitor_.Creating_a_monitor` measure the two public monitor factories. `IMonitor` and `IAwaitableMonitor` each have one implementation.

The cancellation and outer-lock restoration work that prompted the audit is tracked separately on topic `169b7d612f474eb1bb1777707ef8c879`. The audit left them to the work already under way there.

## Shared-state contracts

| Public contract | Matrix and factory | What runs on its rows |
|---|---|---|
| `IShared<T>` | `ISharedMatrixAttribute.Factory<TTest>` creates one thread-shared and two process-shared variants | `Locked`, exclusion, the exposed critical section and its configured lock timeout. |
| `IAwaitableShared<T>` | `IAwaitableSharedMatrixAttribute.Factory<TTest>` creates a thread-shared value, both scopes of process-shared value, and both scopes of interprocess object | Reads, updates, condition waits and async waits, access to the updated value on successive reads, exclusion, contention and configured timeouts. For two wrappers using the same lock, the factory injects one monitor or opens the same named mutex. Reads and updates already waiting through either wrapper enter after release. |
| `IThreadShared<T>` and `IAwaitableThreadShared<T>` | One implementation of each, exercised through their `New` overloads | The exposed monitor and injection of an existing monitor. Two awaitable wrappers given the same monitor observe its same contention count. |
| `IProcessShared<T>` | `MutexScopeMatrixAttribute` selects `IProcessShared.Local` or `IProcessShared.Global` | `Mutex` exposes the critical section used by the wrapper, with the supplied name and scope. |
| `IAwaitableProcessShared<T>` | `IAwaitableProcessSharedMatrixAttribute.Factory<TTest>` creates process-shared values and interprocess objects in both scopes | The exposed mutex, its scope and disposal. The inherited timeouts are covered by the five-row `IAwaitableShared<T>` matrix. |
| `IInterprocessObject<T>` | `MutexScopeMatrixAttribute` and `InterprocessObjectInScope.Open` select `NewLocal` or `NewGlobal` | Visibility of the same stored value through another instance, retention after disposal, deletion, replacement of unreadable content, deserialization errors, JSON options, interrupted writes and read/update performance. The interrupted writer is a child process that opens the same scope as its surviving reader. |

Only `IInterprocessObject<T>` promises a stored value that different processes can read. `IAwaitableProcessShared<T>` can also protect separate in-memory values with the same system mutex. Exclusion between wrappers therefore belongs on all five `IAwaitableShared<T>` rows. Persisted-value assertions belong on the two `IInterprocessObject<T>` rows.

`When_a_consumer_shares_a_value_type` uses compiler diagnostics to cover the reference-type constraint on the interfaces and their factories, including the two `IInterprocessObject` factories. A runtime matrix could only construct types that already compiled.

## Other specifications examined

- `IProcessLock` has one public factory. Windows and Unix use different file-locking implementations selected by the OS. The same public process-lock specifications run on each OS in CI, including contention with a child process and release when the holder dies.
- `Compze.Threading.InternalSpecifications` covers the private interprocess signal, its change counter and the shipping polling policy. Counter increments, signal baselines and the polling schedule are specific to those types. The other polling policies in the fixtures are test instruments.
- `Compze.Threading.Tests` covers `RunOnce`, task exception aggregation and the behavior of the BCL’s `Monitor.Wait`. `LazyCE<T>`, `LockTimeout` and `WaitTimeout` each have their own concrete specifications.
- `IAsyncLockCE` and `IThrowOnReentrancyAsyncLock` are separate public interfaces with one implementation each. Each specifies cancellation, exclusion and release after exceptions. They deliberately differ on reentry by the holding flow. `Compze.Threading.Testing.Specifications` likewise exercises the single implementations of `IThreadGate` and `IGatedCodeSection`, and the concrete `TestingTaskRunner`.

The newly shared named-mutex specifications exposed one production defect. A rejected mutex name left the signal file open in both `IAwaitableMutex` scopes on Windows. The constructor now disposes the signal when acquiring the system mutex fails, and propagates the original exception.


## Synchronous operations with every worker held

The [pool-held checklist](../../../../test/Compze.Threading.Specifications/WithEveryThreadPoolThreadHeld/README.md) lists the surfaces, operations and matrix rows. It includes the synchronous condition notification specification from the cancellation work. These specifications exposed a separate defect in `TestingTaskRunner.Dispose`. Its timeout depended on a free worker even for an actor on a dedicated thread.
