using System.Runtime.ExceptionServices;
using Compze.Contracts;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The threads a memory image state store loads on: the thread that loads, and as many more as make at most <see cref="MaximumThreads"/>,<br/>
/// started for each load operation and stopped when it completes. They process the data needed to restore<br/>
/// taggregates, such as each file to read, deserialize and restore, each row as a query reads it, and the parts of a load cache to read and write.<br/>
/// They also extract keys from restored taggregates and build the store's indexes.</summary>
///<remarks>The work is split into batches, which each thread takes one after another until none is left, so that a thread whose items happen<br/>
/// to be quick takes more of them. Work of one batch runs on the thread that loads alone, starting no thread: so, for a load whose taggregates<br/>
/// fit in one batch, does the restoring of them, the taking of their keys, and the filing of its indexes (<see cref="GetIndexesPerBatch"/>).<br/>
/// The threads are started for the work, rather than taken from the thread pool, so that a busy thread pool doesn't slow a<br/>
/// load, and they run with none of the execution context of the thread that loads, such as its ambient transaction.</remarks>
sealed class LoadingThreads
{
   ///<summary>How many taggregates a thread takes at a time: few enough that the threads finish close together, enough that taking them<br/>
   /// costs next to nothing beside reading, deserializing and restoring them.</summary>
   internal const int TaggregatesPerBatch = 32;

   ///<summary>How many parts of a load cache a thread takes at a time: one, since each holds many taggregates.</summary>
   internal const int LoadCachePartsPerBatch = 1;

   ///<summary>How many indexes a thread files at a time in a load of <paramref name="taggregates"/>: one, since each index files every<br/>
   /// taggregate of the load; but every index in one batch when the taggregates fit in one batch of <see cref="TaggregatesPerBatch"/>.<br/>
   /// So a load whose taggregates the thread that loads restores and takes the keys of alone files its indexes there too, starting no<br/>
   /// thread: starting one costs more than filing so few taggregates.</summary>
   internal static int GetIndexesPerBatch(int taggregates) => taggregates <= TaggregatesPerBatch ? int.MaxValue : 1;

   ///<summary>Rejects fewer than one thread.</summary>
   internal LoadingThreads(int maximumThreads)
   {
      Argument.Assert(maximumThreads >= 1, $"A memory image state store loads on at least one thread, and {maximumThreads} were declared.");
      MaximumThreads = maximumThreads;
   }

   ///<summary>How many threads a load runs on at most, the thread that loads included.</summary>
   internal int MaximumThreads { get; }

   ///<summary>What <paramref name="work"/> gives for each of <paramref name="items"/>, in their order, done in batches of<br/>
   /// <paramref name="itemsPerBatch"/>: as <see cref="MapAsRead{TItem,TResult}"/> does it for items read already.</summary>
   internal IReadOnlyList<TResult> Map<TItem, TResult>(IReadOnlyList<TItem> items, int itemsPerBatch, Func<TItem, TResult> work) =>
      MapAsRead(submitItem =>
                     {
                        foreach(var item in items) submitItem(item);
                     },
                     itemsPerBatch,
                     work);

   ///<summary>Does <paramref name="work"/> for each of <paramref name="items"/>, done in batches of <paramref name="itemsPerBatch"/>, as<br/>
   /// <see cref="Map{TItem,TResult}"/> does: the action can store each result separately.</summary>
   internal void ForEach<TItem>(IReadOnlyList<TItem> items, int itemsPerBatch, Action<TItem> work) =>
      Map(items, itemsPerBatch, item =>
      {
         work(item);
         return true;
      });

   ///<summary>What <paramref name="work"/> gives for each item that <paramref name="read"/> submits as it reads it, in the order read, done in<br/>
   /// batches of <paramref name="itemsPerBatch"/>: such as each row a query returns, as it arrives. <paramref name="read"/> runs on the thread<br/>
   /// that loads, which enqueues each full batch, starting a thread for each batch after the first, up to<br/>
   /// <see cref="MaximumThreads"/> in all, and once the read is over, works on what is left with them. So the work overlaps the read.</summary>
   ///<remarks>If <paramref name="work"/> throws for any item, rethrows, once every thread has stopped, what it threw for the first of the items it<br/>
   /// threw for: no thread takes a batch after the first throw. If <paramref name="read"/> throws, rethrows that, once every thread has<br/>
   /// stopped.</remarks>
   internal IReadOnlyList<TResult> MapAsRead<TItem, TResult>(Action<Action<TItem>> read, int itemsPerBatch, Func<TItem, TResult> work)
   {
      var batches = new Batches<TItem, TResult>(itemsPerBatch, work);
      var threads = new List<Thread>();
      try
      {
         try
         {
            read(item =>
            {
               if(batches.Add(item)) StartThreadIfBelowLimit();
            });
            if(batches.EnqueuePartialBatch()) StartThreadIfBelowLimit();
         }
         finally
         {
            batches.CompleteReading();
         }

         batches.ProcessPendingBatches();
      }
      finally
      {
         foreach(var thread in threads) thread.Join();
      }

      return batches.GetResults();

      void StartThreadIfBelowLimit()
      {
         if(threads.Count >= MaximumThreads - 1) return;
         var thread = new Thread(batches.ProcessPendingBatches) { IsBackground = true, Name = "Compze memory image state store load" };
         thread.UnsafeStart();
         threads.Add(thread);
      }
   }

   ///<summary>The batches for one load operation, including the batch being filled, those queued for the loading threads to<br/>
   /// take one after another, and their results, in the items' order.</summary>
   sealed class Batches<TItem, TResult>
   {
      readonly int _itemsPerBatch;
      readonly Func<TItem, TResult> _work;
      readonly IAwaitableThreadShared<Progress> _progress = IAwaitableThreadShared.New(new Progress());

      //Only the thread that loads, and reads, uses these.
      readonly List<TItem> _currentBatch = [];
      int _queuedItemCount;
      int _queuedBatchCount;

      internal Batches(int itemsPerBatch, Func<TItem, TResult> work)
      {
         _itemsPerBatch = itemsPerBatch;
         _work = work;
      }

      ///<summary>Adds <paramref name="item"/>, just read, to the batch being filled, and enqueues the full batch. True when<br/>
      /// it enqueues a batch after the first: work enough for another thread.</summary>
      internal bool Add(TItem item)
      {
         _currentBatch.Add(item);
         return _currentBatch.Count == _itemsPerBatch && EnqueueCurrentBatch();
      }

      ///<summary>Enqueues the last batch, if the read left one only partly filled. True when it isn't the first: work enough for<br/>
      /// another thread.</summary>
      internal bool EnqueuePartialBatch() => _currentBatch.Count > 0 && EnqueueCurrentBatch();

      bool EnqueueCurrentBatch()
      {
         var batch = new Batch(_queuedItemCount, [.._currentBatch]);
         _queuedItemCount += _currentBatch.Count;
         _currentBatch.Clear();
         _progress.Update(it => it.Enqueue(batch));
         return ++_queuedBatchCount > 1;
      }

      ///<summary>Notifies the loading threads that reading is complete so they stop once the queue is empty.</summary>
      internal void CompleteReading() => _progress.Update(it => it.CompleteReading());

      ///<summary>Takes batch after batch and does the work of its items, until none is left and none is coming, or the work has thrown for an<br/>
      /// item. A thread's entry point: the exception is captured, for <see cref="GetResults"/> to rethrow on the thread that loads.</summary>
      internal void ProcessPendingBatches()
      {
         while(_progress.UpdateWhen(it => it.CanDequeueOrStop, it => it.DequeueOrStop(), timeout: WaitTimeout.Infinite) is {} batch)
         {
            var item = 0;
            try
            {
               for(; item < batch.Items.Length; item++) batch.Results[item] = _work(batch.Items[item]);
            }
#pragma warning disable CA1031 // A thread's entry point: what the work throws is rethrown on the thread that loads, once every thread has stopped.
            catch(Exception exception)
#pragma warning restore CA1031
            {
               var thrown = (batch.FirstItemIndex + item, ExceptionDispatchInfo.Capture(exception));
               _progress.Update(it => it.Record(thrown));
               return;
            }
         }
      }

      ///<summary>The results, once every thread has stopped: or, if the work threw for any item, what it threw for the first of them.</summary>
      internal IReadOnlyList<TResult> GetResults()
      {
         _progress.Read(it => it.FirstFailureInInputOrder)?.Throw();
         return _progress.Read(it => it.SubmittedBatches.SelectMany(batch => batch.Results).ToList());
      }

      ///<summary>Some of the items read, which a thread works on at once, and their results, once it has.</summary>
      sealed class Batch
      {
         internal Batch(int firstItem, TItem[] items)
         {
            FirstItemIndex = firstItem;
            Items = items;
            Results = new TResult[items.Length];
         }

         ///<summary>The number of the batch's first item among every item read, counted from zero.</summary>
         internal int FirstItemIndex { get; }

         internal TItem[] Items { get; }
         internal TResult[] Results { get; }
      }

      ///<summary>How far the threads have got with the batches: those submitted, those still queued, whether more are coming, and what<br/>
      /// the work threw. Not thread safe: the threads share it under a lock.</summary>
      sealed class Progress
      {
         readonly List<Batch> _submittedBatches = [];
         readonly Queue<Batch> _pendingBatches = new();
         readonly List<(int Item, ExceptionDispatchInfo Thrown)> _thrown = [];
         bool _isReadingComplete;

         internal IReadOnlyList<Batch> SubmittedBatches => _submittedBatches;

         internal void Enqueue(Batch batch)
         {
            _submittedBatches.Add(batch);
            _pendingBatches.Enqueue(batch);
         }

         internal void CompleteReading() => _isReadingComplete = true;

         ///<summary>Whether a thread waiting for a batch is to stop waiting: a batch waits, or none will, the read being over or the work having thrown.</summary>
         internal bool CanDequeueOrStop => _pendingBatches.Count > 0 || _isReadingComplete || _thrown.Count > 0;

         ///<summary>The next batch to take: none once the work has thrown for an item, or every batch is taken and none is coming.</summary>
         internal Batch? DequeueOrStop() => _thrown.Count == 0 && _pendingBatches.TryDequeue(out var batch) ? batch : null;

         internal void Record((int Item, ExceptionDispatchInfo Thrown) thrown) => _thrown.Add(thrown);

         ///<summary>What the work threw for the first of the items it threw for, if it threw for any.</summary>
         internal ExceptionDispatchInfo? FirstFailureInInputOrder => _thrown.Count == 0 ? null : _thrown.MinBy(it => it.Item).Thrown;
      }
   }
}
