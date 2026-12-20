using System.Diagnostics;
using Compze.Internals.Logging;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport;

///<summary>Runs callbacks when their time comes on a thread of its own, never on the thread pool. A synchronous remote call's<br/>
/// deadline and a blocking connection attempt's timeout run on it.</summary>
///<remarks>Why it exists: .NET's own timers, <see cref="Timer"/>, <see cref="Task.Delay(TimeSpan)"/> and<br/>
/// <see cref="CancellationTokenSource.CancelAfter(TimeSpan)"/>, run their callbacks on the thread pool. While every pool thread<br/>
/// is busy, as when synchronous callers block them all, those callbacks run late, or not until the pool frees up, and a<br/>
/// deadline meant to end a synchronous call's wait would not end it.</remarks>
///<remarks>One thread serves the whole process, and sleeps until the earliest callback falls due. A callback must be short and<br/>
/// must not block, since it blocks every other callback while it runs. One that throws is logged as an error, and the<br/>
/// others run on.</remarks>
sealed class DedicatedThreadTimer
{
   static readonly DedicatedThreadTimer Shared = new();

   ///<summary>Long enough for any deadline. A longer one is clamped to it, which prevents overflow in the due time calculation.</summary>
   static readonly TimeSpan LongestDelay = TimeSpan.FromDays(365);

   ///<summary>The longest the thread waits at a time: a single wait can't be as long as <see cref="LongestDelay"/>.</summary>
   static readonly TimeSpan LongestWait = TimeSpan.FromHours(1);

   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   readonly SortedSet<ScheduledCallback> _waiting = new(ScheduledCallback.DueTimeComparer);
   Thread? _thread;
   long _lastSequenceNumber;
   ScheduledCallback? _running;

   DedicatedThreadTimer() {}

   ///<summary>Runs <paramref name="callback"/> on the timer's thread once <paramref name="delay"/> has passed, unless the returned<br/>
   /// scheduled callback is disposed first. Disposing it while the callback runs waits for the callback to finish, so that once it is<br/>
   /// disposed, the callback neither runs nor is running. Disposing it from within the callback waits for nothing.</summary>
   internal static IDisposable Schedule(TimeSpan delay, Action callback) => Shared.Add(delay, callback);

   ScheduledCallback Add(TimeSpan delay, Action callback) => _monitor.Update(() =>
   {
      var scheduledCallback = new ScheduledCallback(this, GetDueTimestamp(delay), ++_lastSequenceNumber, callback);
      _waiting.Add(scheduledCallback);
      _thread ??= StartTimerThread();
      return scheduledCallback;
   });

   static long GetDueTimestamp(TimeSpan delay)
   {
      var clamped = delay < TimeSpan.Zero ? TimeSpan.Zero : delay > LongestDelay ? LongestDelay : delay;
      return Stopwatch.GetTimestamp() + (long)(clamped.TotalSeconds * Stopwatch.Frequency);
   }

   Thread StartTimerThread()
   {
      var thread = new Thread(RunDueCallbacks) { IsBackground = true, Name = $"Compze.Tessaging {nameof(DedicatedThreadTimer)}" };
      thread.Start();
      return thread;
   }

   void RunDueCallbacks()
   {
      while(true)
      {
         var due = WaitForNextDueCallback();
         if(due == null) continue;
         due.Run();
         _monitor.Update(() => { _running = null; });
      }
   }

   ///<summary>Waits until the earliest scheduled callback falls due, then takes it, and marks it as running. Null when the wait ended<br/>
   /// for another reason: a new callback became the earliest, the earliest was disposed, or the longest wait passed.</summary>
   ScheduledCallback? WaitForNextDueCallback()
   {
      var earliest = _monitor.Read(() => _waiting.Min);
      var wait = earliest == null ? LongestWait : earliest.TimeUntilDue < LongestWait ? earliest.TimeUntilDue : LongestWait;
      ScheduledCallback? taken = null;
      _monitor.TryUpdateWhen(() => _waiting.Min != earliest || earliest is { IsDue: true }, () =>
      {
         if(_waiting.Min is not { IsDue: true } first) return;
         _waiting.Remove(first);
         _running = taken = first;
      }, waitTimeout: new WaitTimeout(wait));
      return taken;
   }

   void Cancel(ScheduledCallback scheduledCallback) =>
      _monitor.UpdateWhen(() => _running != scheduledCallback || Thread.CurrentThread == _thread, () => { _waiting.Remove(scheduledCallback); });

   ///<summary>One callback, waiting for its time on the timer.</summary>
   sealed class ScheduledCallback(DedicatedThreadTimer timer, long dueTimestamp, long sequenceNumber, Action callback) : IDisposable
   {
      ///<summary>Earliest first, and of two that fall due at the same time, the one scheduled first.</summary>
      internal static readonly IComparer<ScheduledCallback> DueTimeComparer =
         Comparer<ScheduledCallback>.Create((left, right) => left._dueTimestamp != right._dueTimestamp
                                                         ? left._dueTimestamp.CompareTo(right._dueTimestamp)
                                                         : left._sequenceNumber.CompareTo(right._sequenceNumber));

      readonly DedicatedThreadTimer _timer = timer;
      readonly long _dueTimestamp = dueTimestamp;
      readonly long _sequenceNumber = sequenceNumber;
      readonly Action _callback = callback;

      internal bool IsDue => Stopwatch.GetTimestamp() >= _dueTimestamp;

      internal TimeSpan TimeUntilDue => IsDue ? TimeSpan.Zero : Stopwatch.GetElapsedTime(Stopwatch.GetTimestamp(), _dueTimestamp);

#pragma warning disable CA1031 // Every callback of the process runs on this one thread: one that fails must not stop the others, and nothing else waits for its result.
      internal void Run()
      {
         try { _callback(); }
         catch(Exception failure) { this.Log().Error(failure, "A callback of the dedicated timer thread failed."); }
      }
#pragma warning restore CA1031

      public void Dispose() => _timer.Cancel(this);
   }
}
