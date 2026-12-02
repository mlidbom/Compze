using System.Runtime.CompilerServices;
using System.Transactions;
using Compze.Contracts;
using Compze.Internals.SystemCE.TransactionsCE.Testing;
using Compze.Threading.Exceptions;

namespace Compze.Threading.Testing;

public partial interface IThreadGate
{
#pragma warning disable CA1068 // Magnus, topic 70 (2026-12-02): callers pass the gate's timeout override or condition expression more rarely than the cancellation token on these waits.
   ///<summary>Blocks until <paramref name="condition"/> returns true or <paramref name="timeout"/> expires. Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   IThreadGate Await(Func<IThreadGate, bool> condition, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!) => ExecuteWithExclusiveLockWhen(condition, () => {}, cancellationToken, timeout, conditionExpression);

   ///<summary>Blocks until <see cref="IsOpen"/> becomes false or <paramref name="timeout"/> expires. Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   IThreadGate AwaitClosed(CancellationToken cancellationToken = default, WaitTimeout? timeout = null) => Await(@this => !@this.IsOpen, cancellationToken, timeout, conditionExpression:$"!{nameof(IsOpen)}");

   ///<summary>Blocks until <see cref="Queued"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires. Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires first. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   IThreadGate AwaitQueueLengthEqualTo(int count, CancellationToken cancellationToken = default, WaitTimeout? timeout = null) => Await(@this => @this.Queued == count, cancellationToken, timeout, conditionExpression: $"{nameof(Queued)} == {count}");

   ///<summary>Blocks until <see cref="Queued"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires. Returns false if <paramref name="timeout"/> expires, else true. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   bool TryAwaitQueueLengthEqualTo(int count, WaitTimeout? timeout = null, CancellationToken cancellationToken = default) => TryAwait(@this => @this.Queued == count, timeout, cancellationToken, conditionExpression: $"{nameof(Queued)} == {count}");

   ///<summary>Blocks until <see cref="Passed"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires. Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires first. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   IThreadGate AwaitPassedThroughCountEqualTo(int count, CancellationToken cancellationToken = default, WaitTimeout? timeout = null) => Await(@this => @this.Passed == count, cancellationToken, timeout, conditionExpression: $"{nameof(Passed)} == {count}");

   ///<summary>Blocks until <see cref="Passed"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires. Returns false if <paramref name="timeout"/> expires, else true. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   bool TryAwaitPassedThroughCountEqualTo(int count, WaitTimeout? timeout = null, CancellationToken cancellationToken = default) => TryAwait(@this => @this.Passed == count, timeout, cancellationToken, conditionExpression: $"{nameof(Passed)} == {count}");

   ///<summary>The async counterpart of <see cref="Await"/>: awaits, holding no thread, until <paramref name="condition"/> returns true or <paramref name="timeout"/> expires.<br/>
   /// Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   Task AwaitAsync(Func<IThreadGate, bool> condition, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!) => ExecuteWithExclusiveLockWhenAsync(condition, () => {}, cancellationToken, timeout, conditionExpression);

   ///<summary>The async counterpart of <see cref="AwaitClosed"/>: awaits, holding no thread, until <see cref="IsOpen"/> becomes false or <paramref name="timeout"/> expires.<br/>
   /// Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   Task AwaitClosedAsync(CancellationToken cancellationToken = default, WaitTimeout? timeout = null) => AwaitAsync(it => !it.IsOpen, cancellationToken, timeout, conditionExpression: $"!{nameof(IsOpen)}");

   ///<summary>The async counterpart of <see cref="AwaitQueueLengthEqualTo"/>: awaits, holding no thread, until <see cref="Queued"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires.<br/>
   /// Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires first. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   Task AwaitQueueLengthEqualToAsync(int count, CancellationToken cancellationToken = default, WaitTimeout? timeout = null) => AwaitAsync(it => it.Queued == count, cancellationToken, timeout, conditionExpression: $"{nameof(Queued)} == {count}");

   ///<summary>The async counterpart of <see cref="TryAwaitQueueLengthEqualTo"/>: awaits, holding no thread, until <see cref="Queued"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires.<br/>
   /// Returns false if <paramref name="timeout"/> expires, else true. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   Task<bool> TryAwaitQueueLengthEqualToAsync(int count, WaitTimeout? timeout = null, CancellationToken cancellationToken = default) => TryAwaitAsync(it => it.Queued == count, timeout, cancellationToken, conditionExpression: $"{nameof(Queued)} == {count}");

   ///<summary>The async counterpart of <see cref="AwaitPassedThroughCountEqualTo"/>: awaits, holding no thread, until <see cref="Passed"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires.<br/>
   /// Throws <exception cref="AwaitingConditionTimeoutException" /> if <paramref name="timeout"/> expires first. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   Task AwaitPassedThroughCountEqualToAsync(int count, CancellationToken cancellationToken = default, WaitTimeout? timeout = null) => AwaitAsync(it => it.Passed == count, cancellationToken, timeout, conditionExpression: $"{nameof(Passed)} == {count}");

   ///<summary>The async counterpart of <see cref="TryAwaitPassedThroughCountEqualTo"/>: awaits, holding no thread, until <see cref="Passed"/> equals <paramref name="count"/> or <paramref name="timeout"/> expires.<br/>
   /// Returns false if <paramref name="timeout"/> expires, else true. Uses <see cref="WaitTimeout"/> if <paramref name="timeout"/> is null.</summary>
   Task<bool> TryAwaitPassedThroughCountEqualToAsync(int count, WaitTimeout? timeout = null, CancellationToken cancellationToken = default) => TryAwaitAsync(it => it.Passed == count, timeout, cancellationToken, conditionExpression: $"{nameof(Passed)} == {count}");
#pragma warning restore CA1068

   ///<summary>Injects an action that throws <paramref name="exception"/> when threads exit <see cref="IThreadGateVisitor.AwaitPassThrough()"/>.</summary>
   IThreadGate ThrowPostPassThrough(Exception exception) => SetPostPassThroughAction(_ => throw exception);

   ///<summary>Fails the transaction of threads calling <see cref="IThreadGateVisitor.AwaitPassThrough()"/> with <paramref name="exception"/> on prepare.</summary>
   IThreadGate FailTransactionOnPreparePostPassThrough(Exception exception) => SetPostPassThroughAction(_ =>
   {
      State.NotNull(Transaction.Current);
      Transaction.Current.FailOnPrepare(exception);
   });
}
