using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Exceptions;
using System.Runtime.CompilerServices;

namespace Compze.Threading.Testing;

public partial interface IThreadGate
{
   private class Implementation : IThreadGate
   {
      public WaitTimeout WaitTimeout { get; }

      public bool IsOpen { get; private set; }

      public int Queued => _monitor.Read(() => _queuedThreads.Count);
      public int Passed => _monitor.Read(() => _passedThreads.Count);
      public int Requested => Volatile.Read(ref _requested);

      public IReadOnlyList<ThreadSnapshot> PassedThrough => _monitor.Read(() => _passedThreads.ToList());

      public IThreadGate Open() => _monitor.Update(() => LogMethodEntryExit(() =>
      {
         IsOpen = true;
         _singlePass = null;
      })).__(this);

      public IThreadGate Close() => _monitor.Update(() => LogMethodEntryExit(() =>
      {
         IsOpen = false;
      })).__(this);

      public IThreadGate SetPostPassThroughAction(Action<ThreadSnapshot> action) => _monitor.Update(() => LogMethodEntryExit(() =>
      {
         _postPassThroughAction = action;
      })).__(this);

      public ThreadSnapshot AwaitLetOneThreadPassThrough(CancellationToken cancellationToken = default) => LogMethodEntryExit(() =>
      {
         var pass = _monitor.Update(OpenForOnePass, cancellationToken);
         try
         {
            return _monitor.ReadWhen(() => _passedThreads.Count > pass.Index, () => _passedThreads[pass.Index], cancellationToken);
         }
         finally
         {
            WithdrawIfStillOpen(pass);
         }
      });

      public Task<ThreadSnapshot> AwaitLetOneThreadPassThroughAsync(CancellationToken cancellationToken = default) => LogMethodEntryExitAsync(async () =>
      {
         var pass = _monitor.Update(OpenForOnePass, cancellationToken);
         try
         {
            return await _monitor.ReadWhenAsync(() => _passedThreads.Count > pass.Index, () => _passedThreads[pass.Index], cancellationToken).caf();
         }
         finally
         {
            WithdrawIfStillOpen(pass);
         }
      });

      public bool TryAwait(Func<IThreadGate, bool> condition, WaitTimeout? timeout, CancellationToken cancellationToken, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!) =>
         _monitor.Read(() => LogMethodEntryExit(() => _monitor.TryAwait(() => condition(this), cancellationToken, waitTimeout: timeout),
                                                message: $"condition: '{conditionExpression}'",
                                                logResult: true), cancellationToken);

      public Task<bool> TryAwaitAsync(Func<IThreadGate, bool> condition, WaitTimeout? timeout, CancellationToken cancellationToken, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!) =>
         LogMethodEntryExitAsync(() => _monitor.TryAwaitAsync(() => condition(this), cancellationToken, waitTimeout: timeout),
                                 message: $"condition: '{conditionExpression}'",
                                 logResult: true);

      public TResult ExecuteWithExclusiveLockWhen<TResult>(Func<IThreadGate, bool> condition, Func<TResult> func, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!)
         => _monitor.Update(() => LogMethodEntryExit(() =>
                                                     {
                                                        try
                                                        {
                                                           using(_monitor.TakeUpdateLockWhen(() => condition(this), cancellationToken, waitTimeout: timeout))
                                                           {
                                                              return func();
                                                           }
                                                        }
                                                        catch(AwaitingConditionTimeoutException parentException)
                                                        {
                                                           throw TimedOutAwaiting(conditionExpression, parentException);
                                                        }
                                                     },
                                                     message: $"condition: '{conditionExpression}'"), cancellationToken);

      public Task<TResult> ExecuteWithExclusiveLockWhenAsync<TResult>(Func<IThreadGate, bool> condition, Func<TResult> func, CancellationToken cancellationToken = default, WaitTimeout? timeout = null, [CallerArgumentExpression(nameof(condition))] string? conditionExpression = null!)
         => LogMethodEntryExitAsync(async () =>
                                    {
                                       try
                                       {
                                          return await _monitor.UpdateWhenAsync(() => condition(this), func, cancellationToken, waitTimeout: timeout).caf();
                                       }
                                       catch(AwaitingConditionTimeoutException parentException)
                                       {
                                          throw TimedOutAwaiting(conditionExpression, parentException);
                                       }
                                    },
                                    message: $"condition: '{conditionExpression}'");

      public Unit AwaitPassThrough(CancellationToken cancellationToken)
      {
         using var gate = BeginVisit(cancellationToken);
         return LogMethodEntryExit(() =>
         {
            var passingThread = new ThreadSnapshot();
            _monitor.Update(() => _queuedThreads.AddLast(passingThread));
            try
            {
               using(_monitor.TakeUpdateLockWhen(() => IsOpen, cancellationToken)) PassThrough(passingThread);
            }
            catch
            {
               _queuedThreads.Remove(passingThread);
               throw;
            }
         });
      }

      public async Task AwaitPassThroughAsync(CancellationToken cancellationToken)
      {
         //Taken before the first await, so it records the caller's state, such as its ambient transaction.
         var passingThread = new ThreadSnapshot();
         await LogMethodEntryExitAsync(async () =>
         {
            using(BeginVisit(cancellationToken)) _queuedThreads.AddLast(passingThread);
            try
            {
               await _monitor.UpdateWhenAsync(() => IsOpen, () => PassThrough(passingThread), cancellationToken).caf();
            }
            catch
            {
               _monitor.Update(() => _queuedThreads.Remove(passingThread));
               throw;
            }
            return unit;
         }).caf();
      }

      ///<summary>Opens the gate for exactly one pass: the passing thread closes it again. The pass records how many threads had passed before, the index in<br/>
      /// <see cref="_passedThreads"/> the one let through will have. Called holding the lock.</summary>
      SinglePass OpenForOnePass()
      {
         State.Assert(!IsOpen);
         IsOpen = true;
         return _singlePass = new SinglePass(_passedThreads.Count);
      }

      void WithdrawIfStillOpen(SinglePass pass) => _monitor.Update(() =>
      {
         if(_singlePass != pass) return;
         IsOpen = false;
         _singlePass = null;
      });

      ///<summary>Counts every request, including a visitor cancelled while waiting to register at the gate. When the lock is acquired,<br/>
      /// the visitor joins the queue before any other caller can observe the gate.</summary>
      IUpdateLock BeginVisit(CancellationToken cancellationToken)
      {
         try { return _monitor.TakeUpdateLock(cancellationToken); }
         finally { Interlocked.Increment(ref _requested); }
      }

      ///<summary>Lets <paramref name="passingThread"/>, queued at the open gate, pass through it, closing the gate behind it if it was opened for one pass,<br/>
      /// and runs the post-pass-through action. Called holding the update lock, with the gate open.</summary>
      void PassThrough(ThreadSnapshot passingThread)
      {
         if(_singlePass != null)
         {
            _singlePass = null;
            IsOpen = false;
         }

         _queuedThreads.Remove(passingThread);
         _passedThreads.Add(passingThread);
         _postPassThroughAction.Invoke(passingThread);
      }

      AwaitingConditionTimeoutException TimedOutAwaiting(string? conditionExpression, AwaitingConditionTimeoutException parentException) =>
         new(parentException,
             $"""

              Condition: '{conditionExpression}'
              Current state of gate:
              {this}
              Thread pool: {ThreadPoolCE.DescribeState()}
              """);

      internal Implementation(WaitTimeout waitTimeout, string? name = null) : this(waitTimeout, IAwaitableMonitor.New(LockTimeout.Default, waitTimeout), name) {}

      internal Implementation(WaitTimeout waitTimeout, IAwaitableMonitor sharedMonitor, string? name = null)
      {
         Name = name ?? Guid.NewGuid().ToString();
         _monitor = sharedMonitor;
         WaitTimeout = waitTimeout;
      }

      public override string ToString() => $"{{ {nameof(Name)}: {Name} {nameof(IsOpen)} : {IsOpen}, {nameof(Queued)}: {Queued}, {nameof(Passed)}: {Passed}, {nameof(Requested)}: {Requested} }}";

      void LogMethodEntry(string message = "", [CallerMemberName] string method = null!)
      {
         var messageSection = string.IsNullOrEmpty(message) ? "" : $" {message}";
         this.Log().Info($"Thread:{Thread.CurrentThread.GetHashCode()} Entering gate method:{Name}.{method}{messageSection}");
      }

      void LogMethodExit(string message = "", string exitInfo = "", [CallerMemberName] string method = null!)
      {
         var messageSection = string.IsNullOrEmpty(message) ? "" : $" {message}";
         var exitSection = string.IsNullOrEmpty(exitInfo) ? "" : $" {exitInfo}";
         _monitor.Read(() => this.Log().Info($"Thread:{Thread.CurrentThread.GetHashCode()} Exiting gate method:{Name}.{method}{messageSection} {this}{exitSection}"));
      }

      Unit LogMethodEntryExit(Action action, string message = "", bool logResult = false, [CallerMemberName] string method = null!) => LogMethodEntryExit(action.ToFunc(), message, logResult, method);

      TResult LogMethodEntryExit<TResult>(Func<TResult> body, string message = "", bool logResult = false, [CallerMemberName] string method = null!)
      {
         LogMethodEntry(message, method);
         try
         {
            var result = body();
            LogMethodExit(message, logResult ? $"Result: {result}" : "", method);
            return result;
         }
         catch(Exception exception)
         {
            this.Log().Info($"Thread:{Thread.CurrentThread.GetHashCode()} Exiting gate method:{Name}.{method} {message} Exception: {exception.GetType().Name}");
            throw;
         }
      }

      async Task<TResult> LogMethodEntryExitAsync<TResult>(Func<Task<TResult>> body, string message = "", bool logResult = false, [CallerMemberName] string method = null!)
      {
         LogMethodEntry(message, method);
         try
         {
            var result = await body().caf();
            LogMethodExit(message, logResult ? $"Result: {result}" : "", method);
            return result;
         }
         catch(Exception exception)
         {
            this.Log().Info($"Thread:{Thread.CurrentThread.GetHashCode()} Exiting gate method:{Name}.{method} {message} Exception: {exception.GetType().Name}");
            throw;
         }
      }

      string Name { get; }
      readonly IAwaitableMonitor _monitor;
      sealed class SinglePass(int index) { internal int Index { get; } = index; }
      SinglePass? _singlePass;
      Action<ThreadSnapshot> _postPassThroughAction = _ => {};
      int _requested;
      readonly LinkedList<ThreadSnapshot> _queuedThreads = [];
      readonly List<ThreadSnapshot> _passedThreads = [];
   }
}
