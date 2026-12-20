using System.Transactions;
using Compze.Contracts;
using Compze.Threading.Tasks;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Threading;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.Administration._private.Tevents;

///<summary>Dispatches items in order. When full, <see cref="TryEnqueue"/> drops the item and<br/>
/// <see cref="EnqueueWhenCapacityAvailableAsync"/> waits for capacity.</summary>
/// <remarks>The queue and its drop notifications share a lock. The pump reports all drops since the<br/>
/// previous notification before dispatching another item or stopping. It runs without the caller's<br/>
/// execution context or ambient transaction. Exceptions go to <see cref="IBackgroundExceptionReporter"/>.</remarks>
sealed class DroppingDispatchQueue<TItem>
{
   readonly string _pumpTaskName;
   readonly int _capacity;
   readonly Func<TItem, DateTime, Task> _dispatch;
   readonly Func<DateTime, Task> _onItemsDropped;
   readonly IBackgroundExceptionReporter _backgroundExceptionReporter;
   readonly ITaskRunner _taskRunner;
   readonly IAwaitableThreadShared<QueueState> _state = IAwaitableThreadShared.New(new QueueState());

   internal DroppingDispatchQueue(string pumpTaskName, int capacity, Func<TItem, DateTime, Task> dispatch, Func<DateTime, Task> onItemsDropped, IBackgroundExceptionReporter backgroundExceptionReporter, ITaskRunner taskRunner)
   {
      _pumpTaskName = pumpTaskName;
      _capacity = capacity;
      _dispatch = dispatch;
      _onItemsDropped = onItemsDropped;
      _backgroundExceptionReporter = backgroundExceptionReporter;
      _taskRunner = taskRunner;
   }

   ///<summary>Queues <paramref name="item"/>, in constant time. False when the queue was full, and the item dropped.</summary>
   internal bool TryEnqueue(TItem item, DateTime readFromUtc)
   {
      var outcome = _state.Update(it => it.TryEnqueue(item, readFromUtc, _capacity));
      if(outcome == EnqueueOutcome.QueuedWithPumpStartRequired) StartPumpWithoutExecutionContext();
      return outcome != EnqueueOutcome.Dropped;
   }

   ///<summary>Queues <paramref name="item"/> once the queue has room for it, dropping nothing: for a caller that may wait, off<br/>
   /// every path that must not.</summary>
   internal async Task EnqueueWhenCapacityAvailableAsync(TItem item, DateTime readFromUtc, CancellationToken cancellationToken)
   {
      var outcome = await _state.UpdateWhenAsync(it => it.HasRoom(_capacity), it => it.Enqueue(item, readFromUtc), cancellationToken).caf();
      if(outcome == EnqueueOutcome.QueuedWithPumpStartRequired) StartPumpWithoutExecutionContext();
   }

   ///<summary>Waits until the queue is empty, every drop reported, and the pump stopped; throws if that takes longer than<br/>
   /// <paramref name="timeout"/>, as when a call the pump made hangs.</summary>
   internal async Task AwaitDrainedAsync(WaitTimeout timeout) => await _state.AwaitAsync(it => !it.IsPumping, timeout: timeout).caf();

   void StartPumpWithoutExecutionContext()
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
      State.Assert(Transaction.Current == null, $"The pump of {_pumpTaskName} is started with {nameof(ExecutionContext)} flow suppressed, yet an ambient transaction is present.");
      while(_state.Update(it => it.TakeNext(_dispatch, _onItemsDropped)) is {} next)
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
      QueuedWithPumpStartRequired,
      Dropped
   }

   class QueueState
   {
      readonly Queue<(TItem Item, DateTime ReadFromUtc)> _pending = new();
      DateTime? _readFromUtc;

      ///<summary>True while the queue holds an item or an unreported drop, or the pump's last call hasn't returned.</summary>
      internal bool IsPumping { get; private set; }

      internal bool HasRoom(int capacity) => _pending.Count < capacity;

      internal EnqueueOutcome TryEnqueue(TItem item, DateTime readFromUtc, int capacity)
      {
         if(HasRoom(capacity)) return Enqueue(item, readFromUtc);

         //A full queue has its pump running, which reports the drop before it takes the next item.
         if(_readFromUtc == null || readFromUtc < _readFromUtc) _readFromUtc = readFromUtc;
         return EnqueueOutcome.Dropped;
      }

      internal EnqueueOutcome Enqueue(TItem item, DateTime readFromUtc)
      {
         _pending.Enqueue((item, readFromUtc));
         if(IsPumping) return EnqueueOutcome.Queued;
         IsPumping = true;
         return EnqueueOutcome.QueuedWithPumpStartRequired;
      }

      ///<summary>Returns the next drop notification or dispatch. Stops the pump and returns null if neither is pending.</summary>
      internal Func<Task>? TakeNext(Func<TItem, DateTime, Task> dispatch, Func<DateTime, Task> onItemsDropped)
      {
         if(_readFromUtc is {} readFromUtc)
         {
            _readFromUtc = null;
            return () => onItemsDropped(readFromUtc);
         }

         if(_pending.Count > 0)
         {
            var next = _pending.Dequeue();
            return () => dispatch(next.Item, next.ReadFromUtc);
         }

         IsPumping = false;
         return null;
      }
   }
}
