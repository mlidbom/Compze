using System.Collections.Concurrent;
using System.Runtime.ExceptionServices;
using Compze.Contracts;
using static Compze.Contracts.Contract;

namespace Compze.Teventive.MemoryImageStateStore._private.Storage;

///<summary>The threads a memory image state store loads on: the thread that loads, and as many more as make at most <see cref="AtMost"/>,<br/>
/// started for each piece of work a load hands them and ended with it. The storages hand them what turns what they read into restored<br/>
/// taggregates, such as each file to read, deserialize and restore, and the parts of a load cache to read and write.</summary>
///<remarks>The work is split into batches, which each thread takes one after another until none is left, so that a thread whose items happen<br/>
/// to be quick takes more of them. Work of one batch runs on the thread that loads alone, starting no thread. The threads are started for the<br/>
/// work, rather than taken from the thread pool, so that a pool that other work keeps busy doesn't slow a load, and they run with none of the<br/>
/// execution context of the thread that loads, such as its ambient transaction.</remarks>
sealed class LoadingThreads
{
   ///<summary>How many taggregates a thread takes at a time: few enough that the threads finish close together, enough that taking them<br/>
   /// costs next to nothing beside reading, deserializing and restoring them.</summary>
   internal const int TaggregatesPerBatch = 32;

   ///<summary>How many parts of a load cache a thread takes at a time: one, since each holds many taggregates.</summary>
   internal const int LoadCachePartsPerBatch = 1;

   ///<summary>Refuses fewer than one thread.</summary>
   internal LoadingThreads(int atMost)
   {
      Argument.Assert(atMost >= 1, () => $"A memory image state store loads on at least one thread, and {atMost} were declared.");
      AtMost = atMost;
   }

   ///<summary>How many threads a load runs on at most, the thread that loads included.</summary>
   internal int AtMost { get; }

   ///<summary>What <paramref name="work"/> gives for each of <paramref name="items"/>, in their order, done in batches of<br/>
   /// <paramref name="itemsPerBatch"/>. If it throws for any item, rethrows, once every thread has stopped, what it threw for the first of the<br/>
   /// items it threw for: no thread takes a batch after the first throw.</summary>
   internal IReadOnlyList<TResult> Each<TItem, TResult>(IReadOnlyList<TItem> items, int itemsPerBatch, Func<TItem, TResult> work)
   {
      var batches = new Batches<TItem, TResult>(items, itemsPerBatch, work);
      var threads = Math.Min(AtMost, batches.Count);
      if(threads <= 1) return [..items.Select(work)];

      var started = Enumerable.Range(1, threads - 1).Select(_ => new Thread(batches.TakeUntilNoneIsLeft) { IsBackground = true, Name = "Compze memory image state store load" }).ToList();
      foreach(var thread in started) thread.UnsafeStart();
      batches.TakeUntilNoneIsLeft();
      foreach(var thread in started) thread.Join();
      return batches.Results();
   }

   ///<summary>The batches of one piece of work, which the threads take one after another, and its results, in the items' order.</summary>
   sealed class Batches<TItem, TResult>
   {
      readonly IReadOnlyList<TItem> _items;
      readonly int _itemsPerBatch;
      readonly Func<TItem, TResult> _work;
      readonly TResult[] _results;
      readonly ConcurrentQueue<(int Item, ExceptionDispatchInfo Thrown)> _thrown = new();
      int _batchesTaken;

      internal Batches(IReadOnlyList<TItem> items, int itemsPerBatch, Func<TItem, TResult> work)
      {
         _items = items;
         _itemsPerBatch = itemsPerBatch;
         _work = work;
         _results = new TResult[items.Count];
         Count = (items.Count + itemsPerBatch - 1) / itemsPerBatch;
      }

      internal int Count { get; }

      ///<summary>Takes batch after batch and does the work of its items, until none is left, or the work has thrown for an item. A thread's entry<br/>
      /// point: what the work throws is kept, for <see cref="Results"/> to rethrow on the thread that loads.</summary>
      internal void TakeUntilNoneIsLeft()
      {
         for(var batch = TakeABatch(); batch < Count && _thrown.IsEmpty; batch = TakeABatch())
         {
            var item = batch * _itemsPerBatch;
            try
            {
               for(var end = Math.Min(item + _itemsPerBatch, _items.Count); item < end; item++) _results[item] = _work(_items[item]);
            }
#pragma warning disable CA1031 // A thread's entry point: what the work throws is rethrown on the thread that loads, once every thread has stopped.
            catch(Exception exception)
#pragma warning restore CA1031
            {
               _thrown.Enqueue((item, ExceptionDispatchInfo.Capture(exception)));
               return;
            }
         }
      }

      int TakeABatch() => Interlocked.Increment(ref _batchesTaken) - 1;

      ///<summary>The results, once every thread has stopped: or, if the work threw for any item, what it threw for the first of them.</summary>
      internal IReadOnlyList<TResult> Results()
      {
         if(!_thrown.IsEmpty) _thrown.MinBy(it => it.Item).Thrown.Throw();
         return _results;
      }
   }
}
