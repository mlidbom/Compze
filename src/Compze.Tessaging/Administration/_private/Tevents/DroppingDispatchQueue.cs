using System.Transactions;
using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>A bounded queue whose items a pump of its own hands to <c>dispatch</c>, one at a time and in order, while it has any.<br/>
/// Enqueueing never waits: an item that doesn't fit is dropped, and the pump then calls <c>tellOfWhatWasDropped</c> before it<br/>
/// takes the next item, once for however many were dropped meanwhile.</summary>
///<remarks>Whether anything was dropped is kept with the queue, under the same lock, so the pump stops only once the queue is<br/>
/// empty and every drop has been told: none goes untold. The pump runs only while there is work, started with no execution<br/>
/// context flowing to it, so that no caller's ambient transaction reaches what it calls. What a call throws is reported through<br/>
/// the <see cref="IBackgroundExceptionReporter"/>, and the pump goes on.</remarks>
sealed class DroppingDispatchQueue<TItem>
{
   readonly string _pumpTaskName;
   readonly int _capacity;
   readonly Func<TItem, DateTime, Task> _dispatch;
   readonly Func<DateTime, Task> _tellOfWhatWasDropped;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly ITaskRunner _taskRunner;
   readonly IAwaitableThreadShared<NonThreadsafeState> _state = IAwaitableThreadShared.New(new NonThreadsafeState());

   internal DroppingDispatchQueue(string pumpTaskName, int capacity, Func<TItem, DateTime, Task> dispatch, Func<DateTime, Task> tellOfWhatWasDropped, IBackgroundExceptionReporter backgroundExceptionReporter, ITaskRunner taskRunner)
   {
      _pumpTaskName = pumpTaskName;
      _capacity = capacity;
      _dispatch = dispatch;
      _tellOfWhatWasDropped = tellOfWhatWasDropped;
      _backgroundExceptionReporter = backgroundExceptionReporter;
      _taskRunner = taskRunner;
   }

   ///<summary>Queues <paramref name="item"/>, in constant time. False when the queue was full, and the item dropped.</summary>
   internal bool TryEnqueue(TItem item, DateTime readFromUtc)
   {
      var outcome = _state.Update(it => it.TryEnqueue(item, readFromUtc, _capacity));
      if(outcome == EnqueueOutcome.QueuedAndThePumpMustStart) StartThePumpWithNoFlowingExecutionContext();
      return outcome != EnqueueOutcome.Dropped;
   }

   ///<summary>Queues <paramref name="item"/> once the queue has room for it, dropping nothing: for a caller that may wait, off<br/>
   /// every path that must not.</summary>
   internal async Task EnqueueWhenThereIsRoomAsync(TItem item, DateTime readFromUtc, CancellationToken cancellationToken)
   {
      var outcome = await _state.UpdateWhenAsync(it => it.HasRoom(_capacity), it => it.Enqueue(item, readFromUtc), cancellationToken).caf();
      if(outcome == EnqueueOutcome.QueuedAndThePumpMustStart) StartThePumpWithNoFlowingExecutionContext();
   }

   ///<summary>Waits until the queue is empty, every drop told, and the pump stopped; throws if that takes longer than<br/>
   /// <paramref name="timeout"/>, as when a call the pump made hangs.</summary>
   internal async Task AwaitDrainedAsync(WaitTimeout timeout) => await _state.AwaitAsync(it => !it.Pumping, timeout: timeout).caf();

   void StartThePumpWithNoFlowingExecutionContext()
   {
      if(ExecutionContext.IsFlowSuppressed())
      {
         _taskRunner.Run(_pumpTaskName, PumpUntilEmptyAsync);
         return;
      }

      using(ExecutionContext.SuppressFlow())
         _taskRunner.Run(_pumpTaskName, PumpUntilEmptyAsync);
   }

   async Task PumpUntilEmptyAsync()
   {
      State.Assert(Transaction.Current == null, () => $"The pump of {_pumpTaskName} is started with {nameof(ExecutionContext)} flow suppressed, yet an ambient transaction is present.");
      while(_state.Update(it => it.TakeNext(_dispatch, _tellOfWhatWasDropped)) is {} next)
      {
         try
         {
            await next().caf();
         }
#pragma warning disable CA1031 //What a call throws is reported, and must never stop the pump from making the calls after it.
         catch(Exception exception)
#pragma warning restore CA1031
         {
            _backgroundExceptionReporter.ReportException(exception);
         }
      }
   }

   enum EnqueueOutcome
   {
      Queued,
      QueuedAndThePumpMustStart,
      Dropped
   }

   class NonThreadsafeState
   {
      readonly Queue<(TItem Item, DateTime ReadFromUtc)> _pending = new();
      DateTime? _readFromUtc;

      ///<summary>True while the queue holds an item or an untold drop, or the pump's last call hasn't returned.</summary>
      internal bool Pumping { get; private set; }

      internal bool HasRoom(int capacity) => _pending.Count < capacity;

      internal EnqueueOutcome TryEnqueue(TItem item, DateTime readFromUtc, int capacity)
      {
         if(HasRoom(capacity)) return Enqueue(item, readFromUtc);

         //A full queue has its pump running, which tells of the drop before it takes the next item.
         if(_readFromUtc == null || readFromUtc < _readFromUtc) _readFromUtc = readFromUtc;
         return EnqueueOutcome.Dropped;
      }

      internal EnqueueOutcome Enqueue(TItem item, DateTime readFromUtc)
      {
         _pending.Enqueue((item, readFromUtc));
         if(Pumping) return EnqueueOutcome.Queued;
         Pumping = true;
         return EnqueueOutcome.QueuedAndThePumpMustStart;
      }

      ///<summary>The pump's next call: telling of what was dropped, if anything was since it was last told, or else dispatching the<br/>
      /// next item. Null, and the pump stopped, when there is neither.</summary>
      internal Func<Task>? TakeNext(Func<TItem, DateTime, Task> dispatch, Func<DateTime, Task> tellOfWhatWasDropped)
      {
         if(_readFromUtc is {} readFromUtc)
         {
            _readFromUtc = null;
            return () => tellOfWhatWasDropped(readFromUtc);
         }

         if(_pending.Count > 0)
         {
            var next = _pending.Dequeue();
            return () => dispatch(next.Item, next.ReadFromUtc);
         }

         Pumping = false;
         return null;
      }
   }
}
