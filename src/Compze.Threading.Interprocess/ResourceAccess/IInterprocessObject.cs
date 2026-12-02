namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>A strongly-typed object shared across processes. Changes made by one process are immediately visible to all others.
///<para>The object is persisted to disk and survives process restarts and reboots. All reads and updates are atomic and protected by a cross-process mutex.</para>
///</summary>
public interface IInterprocessObject<out T> : IAwaitableProcessShared<T> where T : class
{
   //review-naming: Compze.Threading.Interprocess.ResourceAccess, the namespace IInterprocessObject and its serializers came to from
   //   Compze.InterprocessObject: beside IAwaitableProcessShared<T>, which it extends, as Compze.Threading.ResourceAccess holds IShared<T>.

   ///<summary>Deletes the backing file under the object's mutex, including after this instance has been disposed.<br/>
   /// Every instance sees a new default once the object is created again.<br/>
   /// A file the operating system cannot delete remains in place and the deletion error propagates.</summary>
   void Delete();
}
