using Compze.Internals.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging._private.Transport;

///<summary>A remote call's one deadline and one cancellation decision. The first signal owns the cause, even if the other one<br/>
/// arrives while the waiting caller resumes. Its <see cref="Token"/> is cancelled when the call ends: by its caller, by its<br/>
/// deadline, or by the endpoint stopping.</summary>
///<remarks>On system time <see cref="DedicatedThreadTimer"/> ends the call on time even while every thread-pool<br/>
/// thread is busy. Time is measured from when the lifetime is created, monotonically. On any other clock the call ends<br/>
/// when that clock reaches the deadline's instant.</remarks>
///<remarks><see cref="CreateForCaller"/> cancels inline so a synchronous caller can resume even when all pool threads<br/>
/// are busy. Handler callbacks must run off the timer thread. <see cref="CreateForExecution"/> uses the thread pool<br/>
/// and <see cref="CreateForSynchronousExecution"/> uses a dedicated thread.</remarks>
sealed class RemoteCallLifetime : IDisposable, IAsyncDisposable
{
   enum CancellationReason { None, Caller, Deadline, Endpoint }
   enum TokenCancellationMode { Inline, ThreadPool, DedicatedThread }
   readonly CancellationTokenSource _source = new();
   readonly CancellationToken _caller;
   readonly TokenCancellationMode _tokenCancellationMode;
   readonly IDisposable _deadlineTimer;
   readonly CancellationTokenRegistration _callerRegistration;
   readonly CancellationTokenRegistration _stopRegistration;
   int _cancellationReason;
   Task? _cancellationTask;
   Thread? _cancellationThread;
   internal CancellationToken Token => _source.Token;
   internal bool DeadlineExpired => (CancellationReason)Volatile.Read(ref _cancellationReason) == CancellationReason.Deadline;
   internal RemoteCallBudget Budget { get; }

   ///<summary>The lifetime of a call that a caller here makes to another endpoint, or to this one through its loopback.</summary>
   internal static RemoteCallLifetime CreateForCaller(RemoteCallBudget budget, CancellationToken caller) =>
      new(budget, TokenCancellationMode.Inline, caller, stopping: default);

   ///<summary>The lifetime of executing a call that arrived here: <paramref name="abandoned"/> ends it when its caller abandons it,<br/>
   /// and <paramref name="stopping"/> when the endpoint stops.</summary>
   internal static RemoteCallLifetime CreateForExecution(RemoteCallBudget budget, CancellationToken abandoned, CancellationToken stopping) =>
      new(budget, TokenCancellationMode.ThreadPool, abandoned, stopping);

   ///<summary>The lifetime of executing, on the calling thread, a synchronous call to a type this endpoint serves itself, through its<br/>
   /// loopback: as <see cref="CreateForExecution"/>, except that when the call ends early, its token is cancelled on a thread of its own,<br/>
   /// started then, rather than on the thread pool, so that <see cref="Dispose"/> waits for no pool thread.</summary>
   internal static RemoteCallLifetime CreateForSynchronousExecution(RemoteCallBudget budget, CancellationToken abandoned, CancellationToken stopping) =>
      new(budget, TokenCancellationMode.DedicatedThread, abandoned, stopping);

   RemoteCallLifetime(RemoteCallBudget budget, TokenCancellationMode tokenCancellationMode, CancellationToken caller, CancellationToken stopping)
   {
      Budget = budget;
      _caller = caller;
      _tokenCancellationMode = tokenCancellationMode;
      if(budget.Expired) End(CancellationReason.Deadline);
      _deadlineTimer = RemoteCallTimer.Schedule(budget, () => End(CancellationReason.Deadline));
      _callerRegistration = caller.Register(() => End(CancellationReason.Caller));
      _stopRegistration = stopping.Register(() => End(CancellationReason.Endpoint));
   }

   void End(CancellationReason reason)
   {
      if(Interlocked.CompareExchange(ref _cancellationReason, (int)reason, (int)CancellationReason.None) != (int)CancellationReason.None) return;
      switch(_tokenCancellationMode)
      {
         case TokenCancellationMode.Inline:
            _source.Cancel();
            break;
         case TokenCancellationMode.ThreadPool:
            _cancellationTask = _source.CancelAsync();
            break;
         case TokenCancellationMode.DedicatedThread:
            //Run handler callbacks on a dedicated thread so they cannot block the timer thread.
            var cancellationThread = new Thread(_source.Cancel) { IsBackground = true, Name = "Compze.Tessaging cancelling a synchronous loopback call" };
            Volatile.Write(ref _cancellationThread, cancellationThread);
            cancellationThread.Start();
            break;
      }
   }

   ///<summary>Whether <paramref name="cancellation"/> is this call ending: by its caller, its deadline or the endpoint stopping.</summary>
   internal bool IsCallCancellation(OperationCanceledException cancellation) => cancellation.CancellationToken == Token && Token.IsCancellationRequested;

   ///<summary>Reports <paramref name="cancellation"/> to the caller, preserving whether the handler may have run.</summary>
   internal Exception CreateCallerException(OperationCanceledException cancellation) =>
      CreateCallerException(mayHaveExecuted: cancellation is RemoteCallCanceledException { MayHaveExecuted: true });

   Exception CreateCallerException(bool mayHaveExecuted)
   {
      if((CancellationReason)Volatile.Read(ref _cancellationReason) == CancellationReason.Caller)
         return new RemoteCallCanceledException(mayHaveExecuted, _caller);
      var cause = new TimeoutException($"The remote call deadline {Budget.Deadline.Instant:O} expired.");
      return mayHaveExecuted ? new TessageOutcomeUnknownException("The deadline expired after sending may have begun.", cause)
                             : new TessageNotExecutedException("The deadline expired before sending.", cause);
   }

   ///<summary>Disposes the lifetime of a call (<see cref="CreateForCaller"/>), whose token is cancelled synchronously, or of a synchronous<br/>
   /// execution (<see cref="CreateForSynchronousExecution"/>), whose token is cancelled on a thread of its own, which this waits for.<br/>
   /// Disposing waits for an end that is under way on another thread, such as the timer's, to finish.</summary>
   public void Dispose()
   {
      State.Assert(_tokenCancellationMode != TokenCancellationMode.ThreadPool, () => $"The lifetime of an execution may be cancelling on the thread pool: dispose it with {nameof(DisposeAsync)}, which waits for that.");
      _deadlineTimer.Dispose();
      _callerRegistration.Dispose();
      _stopRegistration.Dispose();
      Volatile.Read(ref _cancellationThread)?.Join();
      _source.Dispose();
   }

   ///<summary>Disposes the lifetime of a call (<see cref="CreateForCaller"/>) or of an execution (<see cref="CreateForExecution"/>), waiting, without<br/>
   /// blocking a thread, for a cancellation under way on the thread pool.</summary>
   public async ValueTask DisposeAsync()
   {
      State.Assert(_tokenCancellationMode != TokenCancellationMode.DedicatedThread, () => $"The lifetime of a synchronous execution may be cancelling on a thread of its own: dispose it with {nameof(Dispose)}, which waits for that thread.");
      _deadlineTimer.Dispose();
      await _callerRegistration.DisposeAsync().caf();
      await _stopRegistration.DisposeAsync().caf();
      try { if(_cancellationTask != null) await _cancellationTask.caf(); }
      finally { _source.Dispose(); }
   }
}
