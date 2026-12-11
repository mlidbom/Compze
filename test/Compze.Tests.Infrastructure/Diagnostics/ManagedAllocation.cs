namespace Compze.Tests.Infrastructure.Diagnostics;

///<summary>How many bytes of managed memory an operation allocates on the calling thread, such as to specify how much memory creating<br/>
/// an object costs. <see cref="Of"/> measures it, and an assertion on <see cref="Bytes"/> shows every measured call's bytes when it fails.</summary>
public sealed class ManagedAllocation
{
   ///<summary>How many calls <see cref="Of"/> measures, after the call that warms the operation up.</summary>
   const int MeasuredCalls = 3;

   ManagedAllocation(long[] bytesOfEachMeasuredCall)
   {
      BytesOfEachMeasuredCall = bytesOfEachMeasuredCall;
      Bytes = bytesOfEachMeasuredCall.Min();
   }

   ///<summary>The bytes the operation allocates: the least that any measured call allocated.</summary>
   ///<remarks>Each call of an operation that takes the same path allocates the same. What the runtime itself allocates on the calling<br/>
   /// thread now and then, such as for its tiered compilation or a cache it rebuilds, only adds to the call it happens in: a measured call<br/>
   /// of the book specifications once counted 2,648 bytes, in a CI run, where every other measurement of it counted 872. So the least is the<br/>
   /// operation's own cost, and it hides nothing the operation allocates on every call.</remarks>
   ///<remarks>An operation that allocates more on some calls than on others, such as one that adds to a list, which grows now and then,<br/>
   /// counts the bytes of its cheapest call.</remarks>
   public long Bytes { get; }

   ///<summary>What each measured call allocated, in the order called. When every one of them is above what the operation used to allocate,<br/>
   /// the operation itself allocates more; when one is, something else allocated on the thread during that call.</summary>
   public IReadOnlyList<long> BytesOfEachMeasuredCall { get; }

   ///<summary>Measures the bytes of managed memory that calling <paramref name="operation"/> allocates on the calling thread, exactly,<br/>
   /// including everything the object it returns allocates for itself when it is created.</summary>
   ///<remarks>It calls <paramref name="operation"/> once to warm it up, so that what only a first call allocates, such as static fields<br/>
   /// initialized on first use, doesn't count, then measures <see cref="MeasuredCalls"/> more calls. So <paramref name="operation"/> must<br/>
   /// be one that can be called again and again, each call taking the same path.</remarks>
   ///<remarks>The object a call returns is passed on to a method call before its measurement ends, so the JIT can't allocate it on the<br/>
   /// stack instead of the heap.</remarks>
   public static ManagedAllocation Of(Func<object> operation)
   {
      GC.KeepAlive(operation());

      var bytesOfEachMeasuredCall = new long[MeasuredCalls];
      for(var call = 0; call < MeasuredCalls; call++)
         bytesOfEachMeasuredCall[call] = BytesAllocatedByACall(operation);

      return new ManagedAllocation(bytesOfEachMeasuredCall);
   }

   static long BytesAllocatedByACall(Func<object> operation)
   {
      var allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
      var returned = operation();
      var allocatedAfter = GC.GetAllocatedBytesForCurrentThread();

      GC.KeepAlive(returned);
      return allocatedAfter - allocatedBefore;
   }
}
