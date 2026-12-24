using System.Runtime.ExceptionServices;
using Compze.Internals.Contracts;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>Loads taggregates using up to <see cref="MaxThreads"/> threads, including the calling thread.<br/>
/// The threads read files, process rows as they arrive, read and write cache parts, restore taggregates<br/>
/// and build indexes.</summary>
///<remarks>Each available thread processes the next queued batch. A single batch runs on the calling thread alone.<br/>
/// The extra threads are dedicated to this operation and do not inherit the caller's execution context or ambient transaction.</remarks>
sealed class LoadingThreads
{
   ///<summary>How many taggregates a thread takes at a time: few enough that the threads finish close together, enough that taking them<br/>
   /// costs next to nothing beside reading, deserializing and restoring them.</summary>
   internal const int TaggregatesPerBatch = 32;

   ///<summary>How many parts of a load cache a thread takes at a time: one, since each holds many taggregates.</summary>
   internal const int LoadCachePartsPerBatch = 1;

   ///<summary>The number of indexes per batch when loading <paramref name="taggregates"/> taggregates.<br/>
   /// If all taggregates fit in one batch, the calling thread builds every index without starting another thread.<br/>
   /// Otherwise each index is a separate batch.</summary>
   internal static int GetIndexesPerBatch(int taggregates) => taggregates <= TaggregatesPerBatch ? int.MaxValue : 1;

   ///<summary>Rejects fewer than one thread.</summary>
   internal LoadingThreads(int maxThreads)
   {
      Argument.Assert(maxThreads >= 1, $"A memory image state store loads on at least one thread, and {maxThreads} were declared.");
      MaxThreads = maxThreads;
   }

   ///<summary>How many threads a load runs on at most, the thread that loads included.</summary>
   internal int MaxThreads { get; }

   ///<summary>Applies <paramref name="work"/> to <paramref name="items"/> in batches of <paramref name="itemsPerBatch"/>.<br/>
   /// Returns the results in input order.</summary>
   internal IReadOnlyList<TResult> Map<TItem, TResult>(IReadOnlyList<TItem> items, int itemsPerBatch, Func<TItem, TResult> work) =>
      MapAsRead(submitItem =>
                     {
                        foreach(var item in items) submitItem(item);
                     },
                     itemsPerBatch,
                     work);

   ///<summary>Runs <paramref name="work"/> for each of <paramref name="items"/> in batches of <paramref name="itemsPerBatch"/>.</summary>
   internal void ForEach<TItem>(IReadOnlyList<TItem> items, int itemsPerBatch, Action<TItem> work) =>
      Map(items, itemsPerBatch, item =>
      {
         work(item);
         return true;
      });

   ///<summary>Processes items in batches of <paramref name="itemsPerBatch"/> while <paramref name="read"/> supplies them.<br/>
   /// The calling thread enqueues batches and starts a worker for each batch after the first, up to <see cref="MaxThreads"/><br/>
   /// threads in total. After reading, it joins the workers in processing pending batches. Results follow input order.</summary>
   ///<remarks>A failure in <paramref name="work"/> stops workers from dequeuing further batches. After all threads stop,<br/>
   /// the caller rethrows the exception from the first failed item in input order. A failure in <paramref name="read"/><br/>
   /// takes precedence.</remarks>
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
         if(threads.Count >= MaxThreads - 1) return;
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

      ///<summary>Returns results in input order after all workers stop. Rethrows the first failure in that order.</summary>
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

      ///<summary>The submitted and pending batches, reading status and exceptions, shared under a lock.</summary>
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

         ///<summary>A worker can stop waiting when a batch is available, reading is complete or an item has failed.</summary>
         internal bool CanDequeueOrStop => _pendingBatches.Count > 0 || _isReadingComplete || _thrown.Count > 0;

         ///<summary>Dequeues a pending batch, or returns null when processing has failed or no further work remains.</summary>
         internal Batch? DequeueOrStop() => _thrown.Count == 0 && _pendingBatches.TryDequeue(out var batch) ? batch : null;

         internal void Record((int Item, ExceptionDispatchInfo Thrown) thrown) => _thrown.Add(thrown);

         ///<summary>The exception from the first failed item in input order, if any.</summary>
         internal ExceptionDispatchInfo? FirstFailureInInputOrder => _thrown.Count == 0 ? null : _thrown.MinBy(it => it.Item).Thrown;
      }
   }
}
