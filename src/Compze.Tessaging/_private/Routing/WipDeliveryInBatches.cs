namespace Compze.Tessaging._private.Routing;

///<summary>What the measurements of the prototype of delivery in batches set and read: the cap on a batch, and how many<br/>
/// batches delivered how many tessages.</summary>
//wip: measures the prototype of the design study src/Compze.Tessaging/dev_docs/WIP/delivering-a-pairs-waiting-tessages-in-batches.md.
//   Not for main.
static class WipDeliveryInBatches
{
   ///<summary>The most tessages one exchange delivers, in the streams created from now on.</summary>
   internal static int MostTessagesInABatch { get; set; } = 100;

   static long _batches;
   static long _tessages;

   internal static void Delivered(int tessages)
   {
      Interlocked.Increment(ref _batches);
      Interlocked.Add(ref _tessages, tessages);
   }

   ///<summary>How many batches delivered how many tessages since the counts were last taken.</summary>
   internal static (long Batches, long Tessages) TakeTheCounts() => (Interlocked.Exchange(ref _batches, 0), Interlocked.Exchange(ref _tessages, 0));
}
