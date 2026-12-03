using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A remote call's one deadline and one cancellation decision. The first signal owns the cause, even if the other one<br/>
/// arrives while the waiting caller resumes. Its <see cref="Token"/> is cancelled when the call ends: by its caller, by its<br/>
/// deadline, or by the endpoint stopping.</summary>
///<remarks>The deadline is kept by the <see cref="PoolFreeTimer"/>, so it ends the call on time also while every thread-pool<br/>
/// thread is busy. Time is measured from when the lifetime is created, monotonically.</remarks>
///<remarks>Its two kinds differ in how the token is cancelled. <see cref="OfACall"/>, the caller's side, cancels it<br/>
/// synchronously on the thread that ends the call, so a synchronous call is woken without a thread-pool thread. Only<br/>
/// Tessaging's own code registers on that token. <see cref="OfAnExecution"/>, the side that executes the call, cancels it on the<br/>
/// pool, since the handler sees that token and may register code of its own on it, which must not run on the thread that<br/>
/// ended the call, such as the pool-free timer's.</remarks>
sealed class RemoteCallLifetime : IDisposable, IAsyncDisposable
{
   enum EndedBy { None, Caller, Deadline, Endpoint }
   readonly CancellationTokenSource _source = new();
   readonly CancellationToken _caller;
   readonly bool _cancelsOnTheThreadThatEndsIt;
   readonly IDisposable _deadlineOnTheTimer;
   readonly CancellationTokenRegistration _callerRegistration;
   readonly CancellationTokenRegistration _stopRegistration;
   int _endedBy;
   Task? _cancellingOnThePool;
   internal CancellationToken Token => _source.Token;
   internal bool DeadlineExpired => (EndedBy)Volatile.Read(ref _endedBy) == EndedBy.Deadline;
   internal RemoteCallDeadline Deadline { get; }

   ///<summary>The lifetime of a call that a caller here makes to another endpoint, or to this one through its loopback.</summary>
   internal static RemoteCallLifetime OfACall(RemoteCallDeadline deadline, CancellationToken caller) =>
      new(deadline, cancelsOnTheThreadThatEndsIt: true, caller, stopping: default);

   ///<summary>The lifetime of executing a call that arrived here: <paramref name="abandoned"/> ends it when its caller abandons it,<br/>
   /// and <paramref name="stopping"/> when the endpoint stops.</summary>
   internal static RemoteCallLifetime OfAnExecution(RemoteCallDeadline deadline, CancellationToken abandoned, CancellationToken stopping) =>
      new(deadline, cancelsOnTheThreadThatEndsIt: false, abandoned, stopping);

   RemoteCallLifetime(RemoteCallDeadline deadline, bool cancelsOnTheThreadThatEndsIt, CancellationToken caller, CancellationToken stopping)
   {
      Deadline = deadline;
      _caller = caller;
      _cancelsOnTheThreadThatEndsIt = cancelsOnTheThreadThatEndsIt;
      var budget = deadline.Instant - DateTimeOffset.UtcNow;
      if(budget <= TimeSpan.Zero) End(EndedBy.Deadline);
      _deadlineOnTheTimer = PoolFreeTimer.Schedule(budget, () => End(EndedBy.Deadline));
      _callerRegistration = caller.Register(() => End(EndedBy.Caller));
      _stopRegistration = stopping.Register(() => End(EndedBy.Endpoint));
   }

   void End(EndedBy reason)
   {
      if(Interlocked.CompareExchange(ref _endedBy, (int)reason, (int)EndedBy.None) != (int)EndedBy.None) return;
      if(_cancelsOnTheThreadThatEndsIt) _source.Cancel();
      else _cancellingOnThePool = _source.CancelAsync();
   }

   ///<summary>Whether <paramref name="cancellation"/> is this call ending: by its caller, its deadline or the endpoint stopping.</summary>
   internal bool EndedWith(OperationCanceledException cancellation) => cancellation.CancellationToken == Token && Token.IsCancellationRequested;

   ///<summary>What the caller is told of a call that ended with <paramref name="cancellation"/>: a cancellation that may have<br/>
   /// executed (a <see cref="RemoteCallCanceledException"/> saying so) or not.</summary>
   internal Exception CallerAbandoned(OperationCanceledException cancellation) =>
      CallerAbandoned(mayHaveExecuted: cancellation is RemoteCallCanceledException { MayHaveExecuted: true });

   Exception CallerAbandoned(bool mayHaveExecuted)
   {
      if((EndedBy)Volatile.Read(ref _endedBy) == EndedBy.Caller)
         return new RemoteCallCanceledException(mayHaveExecuted, _caller);
      var cause = new TimeoutException($"The remote call deadline {Deadline.Instant:O} expired.");
      return mayHaveExecuted ? new TessageOutcomeUnknownException("The deadline expired after sending may have begun.", cause)
                             : new TessageNotExecutedException("The deadline expired before sending.", cause);
   }

   ///<summary>Disposes the lifetime of a call (<see cref="OfACall"/>), whose token is cancelled synchronously, so nothing is left to<br/>
   /// wait for. Disposing waits for an end that is under way on another thread, such as the timer's, to finish.</summary>
   public void Dispose()
   {
      State.Assert(_cancelsOnTheThreadThatEndsIt, () => $"The lifetime of an execution may be cancelling on the thread pool: dispose it with {nameof(DisposeAsync)}, which waits for that.");
      _deadlineOnTheTimer.Dispose();
      _callerRegistration.Dispose();
      _stopRegistration.Dispose();
      _source.Dispose();
   }

   ///<summary>Disposes either kind of lifetime, waiting, without holding a thread, for a cancellation under way on the thread pool.</summary>
   public async ValueTask DisposeAsync()
   {
      _deadlineOnTheTimer.Dispose();
      await _callerRegistration.DisposeAsync().caf();
      await _stopRegistration.DisposeAsync().caf();
      try { if(_cancellingOnThePool != null) await _cancellingOnThePool.caf(); }
      finally { _source.Dispose(); }
   }
}
