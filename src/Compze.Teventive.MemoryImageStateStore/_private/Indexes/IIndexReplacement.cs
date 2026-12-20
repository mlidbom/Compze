namespace Compze.Teventive.MemoryImageStateStore._private.Indexes;

///<summary>A replacement index built from restored taggregates. The store installs it after all the indexes are ready.</summary>
///<remarks>The <see cref="Storage.LoadingThreads"/> extract keys for multiple taggregates in parallel.<br/>
/// Once extraction is complete, they can build lookups in parallel. Each lookup is built on a single thread.</remarks>
interface IIndexReplacement
{
   ///<summary>Runs the index's key function on the taggregate at <paramref name="position"/> among those the load restored, if it is of the<br/>
   /// index's class, and records the keys it returns. Called once for each position, on any of the loading threads.</summary>
   void ExtractKeys(int position);

   ///<summary>Groups taggregate references by key after all loading threads have finished extracting keys.</summary>
   void BuildLookupByKey();

   ///<summary>Replaces the current index after every replacement lookup has been built.</summary>
   void Install();
}
