using System.Runtime.ExceptionServices;
using Compze.Contracts;
using Compze.Threading;
using Compze.Threading.ResourceAccess;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The threads a memory image state store loads on: the thread that loads, and as many more as make at most <see cref="AtMost"/>,<br/>
/// started for each piece of work a load hands them and ended with it. The storages hand them what turns what they read into restored<br/>
/// taggregates, such as each file to read, deserialize and restore, each row as a query reads it, and the parts of a load cache to read and write.<br/>
/// The store hands them the building of its indexes: the keys of each taggregate restored, and the filing of each index.</summary>
///<remarks>The work is split into batches, which each thread takes one after another until none is left, so that a thread whose items happen<br/>
/// to be quick takes more of them. Work of one batch runs on the thread that loads alone, starting no thread: so, for a load whose taggregates<br/>
/// fit in one batch, does the restoring of them, the taking of their keys, and the filing of its indexes (<see cref="IndexesPerBatchInALoadOf"/>).<br/>
/// The threads are started for the work, rather than taken from the thread pool, so that a pool that other work keeps busy doesn't slow a<br/>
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
   internal static int IndexesPerBatchInALoadOf(int taggregates) => taggregates <= TaggregatesPerBatch ? int.MaxValue : 1;

   ///<summary>Refuses fewer than one thread.</summary>
   internal LoadingThreads(int atMost)
   {
      Argument.Assert(atMost >= 1, () => $"A memory image state store loads on at least one thread, and {atMost} were declared.");
      AtMost = atMost;
   }

   ///<summary>How many threads a load runs on at most, the thread that loads included.</summary>
   internal int AtMost { get; }

   ///<summary>What <paramref name="work"/> gives for each of <paramref name="items"/>, in their order, done in batches of<br/>
   /// <paramref name="itemsPerBatch"/>: as <see cref="EachAsItIsRead{TItem,TResult}"/> does it for items read already.</summary>
   internal IReadOnlyList<TResult> Each<TItem, TResult>(IReadOnlyList<TItem> items, int itemsPerBatch, Func<TItem, TResult> work) =>
      EachAsItIsRead(handOver =>
                     {
                        foreach(var item in items) handOver(item);
                     },
                     itemsPerBatch,
                     work);

   ///<summary>Does <paramref name="work"/> for each of <paramref name="items"/>, done in batches of <paramref name="itemsPerBatch"/>, as<br/>
   /// <see cref="Each{TItem,TResult}"/> does: work that gives no result, such as one that keeps it in a place of its own for each item.</summary>
   internal void Each<TItem>(IReadOnlyList<TItem> items, int itemsPerBatch, Action<TItem> work) =>
      Each(items, itemsPerBatch, item =>
      {
         work(item);
         return true;
      });

   ///<summary>What <paramref name="work"/> gives for each item that <paramref name="read"/> hands over as it reads it, in the order read, done in<br/>
   /// batches of <paramref name="itemsPerBatch"/>: such as each row a query returns, as it arrives. <paramref name="read"/> runs on the thread<br/>
   /// that loads, which hands each batch to the threads as it fills, starting a thread for each batch after the first, up to<br/>
   /// <see cref="AtMost"/> in all, and once the read is over, works on what is left with them. So the work overlaps the read.</summary>
   ///<remarks>If <paramref name="work"/> throws for any item, rethrows, once every thread has stopped, what it threw for the first of the items it<br/>
   /// threw for: no thread takes a batch after the first throw. If <paramref name="read"/> throws, rethrows that, once every thread has<br/>
   /// stopped.</remarks>
   internal IReadOnlyList<TResult> EachAsItIsRead<TItem, TResult>(Action<Action<TItem>> read, int itemsPerBatch, Func<TItem, TResult> work)
   {
      var batches = new Batches<TItem, TResult>(itemsPerBatch, work);
      var threads = new List<Thread>();
      try
      {
         try
         {
            read(item =>
            {
               if(batches.Add(item)) StartAThreadIfFewerRun();
            });
            if(batches.HandOverWhatIsLeft()) StartAThreadIfFewerRun();
         }
         finally
         {
            batches.EndTheRead();
         }

         batches.TakeUntilNoneIsLeft();
      }
      finally
      {
         foreach(var thread in threads) thread.Join();
      }

      return batches.Results();

      void StartAThreadIfFewerRun()
      {
         if(threads.Count >= AtMost - 1) return;
         var thread = new Thread(batches.TakeUntilNoneIsLeft) { IsBackground = true, Name = "Compze memory image state store load" };
         thread.UnsafeStart();
         threads.Add(thread);
      }
   }

   ///<summary>The batches of one piece of work: the batch the thread that loads is filling as it reads, those it has handed to the threads to<br/>
   /// take one after another, and their results, in the items' order.</summary>
   sealed class Batches<TItem, TResult>
   {
      readonly int _itemsPerBatch;
      readonly Func<TItem, TResult> _work;
      readonly IAwaitableThreadShared<Progress> _progress = IAwaitableThreadShared.New(new Progress());

      //Only the thread that loads, and reads, uses these.
      readonly List<TItem> _beingRead = [];
      int _itemsHandedOver;
      int _batchesHandedOver;

      internal Batches(int itemsPerBatch, Func<TItem, TResult> work)
      {
         _itemsPerBatch = itemsPerBatch;
         _work = work;
      }

      ///<summary>Adds <paramref name="item"/>, just read, to the batch being filled, and hands the batch to the threads once it is full. True when<br/>
      /// it hands one over that isn't the first: work enough for another thread.</summary>
      internal bool Add(TItem item)
      {
         _beingRead.Add(item);
         return _beingRead.Count == _itemsPerBatch && HandOverTheBatchBeingRead();
      }

      ///<summary>Hands the last batch to the threads, if the read left one only partly filled. True when it isn't the first: work enough for<br/>
      /// another thread.</summary>
      internal bool HandOverWhatIsLeft() => _beingRead.Count > 0 && HandOverTheBatchBeingRead();

      bool HandOverTheBatchBeingRead()
      {
         var batch = new Batch(_itemsHandedOver, [.._beingRead]);
         _itemsHandedOver += _beingRead.Count;
         _beingRead.Clear();
         _progress.Update(it => it.HandOver(batch));
         return ++_batchesHandedOver > 1;
      }

      ///<summary>Tells the threads that no batch is coming but those handed over, so that each ends once none is left.</summary>
      internal void EndTheRead() => _progress.Update(it => it.EndTheRead());

      ///<summary>Takes batch after batch and does the work of its items, until none is left and none is coming, or the work has thrown for an<br/>
      /// item. A thread's entry point: what the work throws is kept, for <see cref="Results"/> to rethrow on the thread that loads.</summary>
      internal void TakeUntilNoneIsLeft()
      {
         while(_progress.UpdateWhen(it => it.MayHaveABatchToTake, it => it.TakeABatch(), timeout: WaitTimeout.Infinite) is {} batch)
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
               var thrown = (batch.FirstItem + item, ExceptionDispatchInfo.Capture(exception));
               _progress.Update(it => it.Record(thrown));
               return;
            }
         }
      }

      ///<summary>The results, once every thread has stopped: or, if the work threw for any item, what it threw for the first of them.</summary>
      internal IReadOnlyList<TResult> Results()
      {
         _progress.Read(it => it.ThrownForTheFirstItem)?.Throw();
         return _progress.Read(it => it.HandedOver.SelectMany(batch => batch.Results).ToList());
      }

      ///<summary>Some of the items read, which a thread works on at once, and their results, once it has.</summary>
      sealed class Batch
      {
         internal Batch(int firstItem, TItem[] items)
         {
            FirstItem = firstItem;
            Items = items;
            Results = new TResult[items.Length];
         }

         ///<summary>The number of the batch's first item among every item read, counted from zero.</summary>
         internal int FirstItem { get; }

         internal TItem[] Items { get; }
         internal TResult[] Results { get; }
      }

      ///<summary>How far the threads have got with the batches: those handed over, those waiting to be taken, whether more are coming, and what<br/>
      /// the work threw. Not thread safe: the threads share it under a lock.</summary>
      sealed class Progress
      {
         readonly List<Batch> _handedOver = [];
         readonly Queue<Batch> _waiting = new();
         readonly List<(int Item, ExceptionDispatchInfo Thrown)> _thrown = [];
         bool _isTheReadOver;

         internal IReadOnlyList<Batch> HandedOver => _handedOver;

         internal void HandOver(Batch batch)
         {
            _handedOver.Add(batch);
            _waiting.Enqueue(batch);
         }

         internal void EndTheRead() => _isTheReadOver = true;

         ///<summary>Whether a thread waiting for a batch is to stop waiting: a batch waits, or none will, the read being over or the work having thrown.</summary>
         internal bool MayHaveABatchToTake => _waiting.Count > 0 || _isTheReadOver || _thrown.Count > 0;

         ///<summary>The next batch to take: none once the work has thrown for an item, or every batch is taken and none is coming.</summary>
         internal Batch? TakeABatch() => _thrown.Count == 0 && _waiting.TryDequeue(out var batch) ? batch : null;

         internal void Record((int Item, ExceptionDispatchInfo Thrown) thrown) => _thrown.Add(thrown);

         ///<summary>What the work threw for the first of the items it threw for, if it threw for any.</summary>
         internal ExceptionDispatchInfo? ThrownForTheFirstItem => _thrown.Count == 0 ? null : _thrown.MinBy(it => it.Item).Thrown;
      }
   }
}
