namespace Compze.Teventive.MemoryImageStateStore._private;

///<summary>The replacement of one index that a load builds, to file exactly the taggregates the load restored: first it takes the keys of<br/>
/// each, then files each under its keys, and once every index of the load is built, it takes the index's place.</summary>
///<remarks>The load builds them all on its <see cref="Storage.LoadingThreads"/>: it takes the keys of many taggregates at once, each one's<br/>
/// for every index, then has the replacements file many <see cref="KeyShare"/>s at once, so that it waits on no one index's filing.</remarks>
interface IIndexReplacement
{
   ///<summary>Runs the index's key function on the taggregate at <paramref name="position"/> among those the load restored, if it is of the<br/>
   /// index's class, and keeps the keys it gives. Called once for each position, on any of the loading threads.</summary>
   void TakeTheKeysOf(int position);

   ///<summary>Files each taggregate under those of its keys that are in <paramref name="share"/>: called once for each share, on any of the<br/>
   /// loading threads, once every position's keys are taken.</summary>
   void FileUnderTheKeysIn(KeyShare share);

   ///<summary>Puts the replacement in the index's place: called once every share of every index of the load is filed.</summary>
   void Install();
}
