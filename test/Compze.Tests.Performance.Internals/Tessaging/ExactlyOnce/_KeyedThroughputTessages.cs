using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

// ReSharper disable MemberCanBeInternal serialization...

namespace Compze.Tests.Performance.Internals.Tessaging.ExactlyOnce;

///<summary>An exactly-once tevent about the thing with the key <see cref="Key"/>, that a <see cref="KeyedSenderAndReceiver"/>'s<br/>
/// Sender publishes to its Receiver, to measure what the order the Receiver handles them in costs.</summary>
public interface IKeyedThroughputTevent : IExactlyOnceTevent
{
   ///<summary>The thing the tevent is about: the tevents of one key are published one after another.</summary>
   Guid Key { get; }

   ///<summary>The tevent's number among those of its key, from 1, in the order they are published.</summary>
   int NumberWithinItsKey { get; }

   ///<summary>How long the Receiver's handler waits before it ends, as a handler that waits for something outside its process does.</summary>
   int HandlerWorkMilliseconds { get; }

   ///<summary>True for a tevent that the Receiver's ordering partitioner declines, though it has a key: it keeps its place among<br/>
   /// all the others.</summary>
   bool IsDeclinedByThePartitioner { get; }

   ///<summary>The Sender published it.</summary>
   interface Published : IKeyedThroughputTevent;
}

///<summary>The <see cref="IKeyedThroughputTevent.Published"/> a <see cref="KeyedSenderAndReceiver"/>'s Sender publishes.</summary>
public class KeyedThroughputTevent : IKeyedThroughputTevent.Published
{
   public KeyedThroughputTevent(Guid key, int numberWithinItsKey, int handlerWorkMilliseconds, bool isDeclinedByThePartitioner)
   {
      Key = key;
      NumberWithinItsKey = numberWithinItsKey;
      HandlerWorkMilliseconds = handlerWorkMilliseconds;
      IsDeclinedByThePartitioner = isDeclinedByThePartitioner;
   }

   public TessageId Id { get; private set; } = TessageId.New();
   public Guid Key { get; set; }
   public int NumberWithinItsKey { get; set; }
   public int HandlerWorkMilliseconds { get; set; }
   public bool IsDeclinedByThePartitioner { get; set; }
}
