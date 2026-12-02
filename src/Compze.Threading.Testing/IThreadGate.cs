using Compze.Threading.Exceptions;
using System.Runtime.CompilerServices;

namespace Compze.Threading.Testing;

///<summary>
///
/// Observes and controls the behavior of calls to <see cref="IThreadGateVisitor.AwaitPassThrough()"/> in order to control threads to deterministically test how they behave in race conditions.<br/>
/// <br/>
/// <see cref="IsOpen"/> controls whether <see cref="IThreadGateVisitor.AwaitPassThrough()"/> blocks or not.<br/>
/// When the gate is closed one thread at a time can be allowed through by calling <see cref="AwaitLetOneThreadPassThrough"/><br/>
/// <br/>
/// When a thread calls <see cref="IThreadGateVisitor.AwaitPassThrough()"/> the gate registers information about the calling thread in <see cref="IThreadGate.Requested"/> and <see cref="IThreadGate.Queued"/> immediately and in<br/>
/// <see cref="IThreadGate.PassedThrough"/>, <see cref="IThreadGate.Passed"/> and <see cref="IThreadGate.Queued"/> (decrementing) before the thread exits the gate.
///
/// Test code can deterministically coordinate threads to trigger the specific race condition they wish to test by using <see cref="TryAwait"/><br/>
/// and the various default interface methods and extension methods based on it, combined with <see cref="AwaitLetOneThreadPassThrough"/> and <see cref="Open"/> and <see cref="Close"/><br/>
/// <br/>
/// Every wait has an <c>…Async</c> counterpart that holds no thread while it waits: <see cref="TryAwaitAsync"/>, <see cref="AwaitLetOneThreadPassThroughAsync"/>,<br/>
/// <see cref="IThreadGateVisitor.AwaitPassThroughAsync()"/> and the default interface methods based on them. An async test that waits synchronously<br/>
/// parks a thread-pool thread for as long as it waits, a thread the code under test may need to run on.
/// </summary>
public partial interface IThreadGate : IThreadGateVisitor
{
   ///<summary>Returns a new <see cref="IThreadGate"/> with <c><see cref="IsOpen"/> == false</c>, using the supplied <paramref name="timeout"/> and <paramref name="name"/>. Auto generates a name if none is supplied.</summary>
   static IThreadGate NewClosed(WaitTimeout timeout, string? name = null) => new Implementation(timeout, name);
   ///<summary>Returns a new <see cref="IThreadGate"/> with <c><see cref="IsOpen"/> == true</c>, using the supplied <paramref name="timeout"/> and <paramref name="name"/>. Auto generates a name if none is supplied.</summary>
   static IThreadGate NewOpen(WaitTimeout timeout, string? name = null) => NewClosed(timeout, name).Open();

   ///<summary>Returns a new Closed <see cref="IThreadGate"/> using the supplied <paramref name="monitor"/>, <paramref name="timeout"/> and <paramref name="name"/>. Auto generates a name if none is supplied. Useful when <paramref name="monitor"/> needs to be shared in order to guarantee atomicity of operations involving multiple gates etc.</summary>
   internal static IThreadGate NewClosed(WaitTimeout timeout, IAwaitableMonitor monitor, string? name = null) => new Implementation(timeout, monitor, name);

   ///<summary>Sets <see cref="IsOpen"/> to true, making <see cref="IThreadGateVisitor.AwaitPassThrough()"/> a non-blocking operation and releasing any threads currently blocking there.</summary>
   IThreadGate Open();

   ///<summary>Lets a single thread exit <see cref="IThreadGateVisitor.AwaitPassThrough()"/> and returns the <see cref="ThreadSnapshot"/> of that thread.</summary>
   ThreadSnapshot AwaitLetOneThreadPassThrough(CancellationToken cancellationToken = default);

   ///<summary>The async counterpart of <see cref="AwaitLetOneThreadPassThrough"/>: lets a single thread exit <see cref="IThreadGateVisitor.AwaitPassThrough()"/><br/>
   /// or <see cref="IThreadGateVisitor.AwaitPassThroughAsync()"/>, holding no thread while it waits for that, and returns the <see cref="ThreadSnapshot"/> of that thread.</summary>
   Task<ThreadSnapshot> AwaitLetOneThreadPassThroughAsync(CancellationToken cancellationToken = default);

   ///<summary>Sets <see cref="IsOpen"/> to false, making all callers to <see cref="IThreadGateVisitor.AwaitPassThrough()"/> block.</summary>
   IThreadGate Close();

   ///<summary>Injects an action that will be called at the end of every <see cref="IThreadGateVisitor.AwaitPassThrough()"/> invocation.</summary>
   IThreadGate SetPostPassThroughAction(Action<ThreadSnapshot> action);

#pragma warning disable CA1068 // Magnus, topic 70 (2026-12-02): callers pass the optional timeout or condition expression more rarely than the cancellation token.
   ///<summary>Blocks until the gate is in a state which satisfies <paramref name="condition"/> then executes <paramref name="action"/>. Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires before <paramref name="condition"/> becomes true.</summary>
   IThreadGate ExecuteWithExclusiveLockWhen(Func<IThreadGate, bool> condition, Action action, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!) => ExecuteWithExclusiveLockWhen(condition, action.ToFunc(), cancellationToken, timeout, conditionExpression).__(this);

   ///<summary>Blocks until the gate is in a state which satisfies <paramref name="condition"/> then executes <paramref name="func"/>. Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires before <paramref name="condition"/> becomes true.</summary>
   TResult ExecuteWithExclusiveLockWhen<TResult>(Func<IThreadGate, bool> condition, Func<TResult> func, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!);

   ///<summary>Blocks until the gate is in a state which satisfies <paramref name="condition"/> or <paramref name="timeout"/> expires. Returns false if <paramref name="timeout"/> expires, else true.</summary>
   bool TryAwait(Func<IThreadGate, bool> condition, WaitTimeout? timeout = null, CancellationToken cancellationToken = default, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!);

   ///<summary>The async counterpart of <see cref="ExecuteWithExclusiveLockWhen(Func{IThreadGate, bool}, Action, CancellationToken, Nullable{Compze.Threading.WaitTimeout}, string)"/>: awaits, holding no thread,<br/>
   /// until the gate is in a state which satisfies <paramref name="condition"/>, then executes <paramref name="action"/> with exclusive access to the gate's state.<br/>
   /// Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires before <paramref name="condition"/> becomes true.</summary>
   Task ExecuteWithExclusiveLockWhenAsync(Func<IThreadGate, bool> condition, Action action, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!) =>
      ExecuteWithExclusiveLockWhenAsync(condition, action.ToFunc(), cancellationToken, timeout, conditionExpression);

   ///<summary>The async counterpart of <see cref="ExecuteWithExclusiveLockWhen{TResult}"/>: awaits, holding no thread, until the gate is in a state which satisfies<br/>
   /// <paramref name="condition"/>, then executes <paramref name="func"/> with exclusive access to the gate's state and returns its result.<br/>
   /// Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires before <paramref name="condition"/> becomes true.</summary>
   Task<TResult> ExecuteWithExclusiveLockWhenAsync<TResult>(Func<IThreadGate, bool> condition, Func<TResult> func, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!);

   ///<summary>The async counterpart of <see cref="TryAwait"/>: awaits, holding no thread, until the gate is in a state which satisfies <paramref name="condition"/><br/>
   /// or <paramref name="timeout"/> expires. Returns false if <paramref name="timeout"/> expires, else true.</summary>
   Task<bool> TryAwaitAsync(Func<IThreadGate, bool> condition, WaitTimeout? timeout = null, CancellationToken cancellationToken = default, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!);
#pragma warning restore CA1068

   ///<summary>If false all callers of <see cref="IThreadGateVisitor.AwaitPassThrough()"/> block, otherwise not.</summary>
   bool IsOpen { get; }
   ///<summary>The number of threads currently blocked at <see cref="IThreadGateVisitor.AwaitPassThrough()"/>.</summary>
   int Queued { get; }
   ///<summary>The total number of threads that have called <see cref="IThreadGateVisitor.AwaitPassThrough()"/> regardless of whether they are still blocked or not.</summary>
   int Requested { get; }
   ///<summary>The total number of threads that have exited <see cref="IThreadGateVisitor.AwaitPassThrough()"/>.</summary>
   int Passed { get; }
   ///<summary>The timeout used in calls to <c>Await*</c> methods if the <c>timeout</c> passed is null. </summary>
   WaitTimeout WaitTimeout { get; }

   ///<summary>A <see cref="ThreadSnapshot"/> for each thread that has exited <see cref="IThreadGateVisitor.AwaitPassThrough()"/>. Can be used to examine the order of threads passing through, and their state at the time, such as whether they were executing a transaction.</summary>
   IReadOnlyList<ThreadSnapshot> PassedThrough { get; }
}
