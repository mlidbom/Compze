# Synchronous operations of SystemBX with every thread-pool worker held

Each specification here runs one synchronous operation of a Compze.Internals.SystemBX surface through
`Threading.EveryThreadPoolThreadHeld`, in Compze.Tests.Infrastructure, in the nonparallel collection. An operation that finishes
needs no pool thread; one that waits for one fails here at once. When an operation needs another actor to make progress,
that actor uses a dedicated thread. `EveryThreadPoolThreadHeldNamespacePolicy`, in Compze.Tests.CodePolicies, keeps every
specification that holds the pool in this namespace, and checks that each one here does.

Run this checklist with `C-Test -Filter 'FullyQualifiedName~Compze.Internals.SystemBX.Tests.WithEveryThreadPoolThreadHeld.'`.

| Surface | Synchronous operations | Implementations exercised |
|---|---|---|
| `IAsyncLock` and `IThrowOnReentrancyAsyncLock` | `Locked` waits for an independent flow to release its hold | Each public interface's own implementation |

The Threading family's own such specifications moved with it to mlidbom/Compze.Utilities on 2026-12-05.
