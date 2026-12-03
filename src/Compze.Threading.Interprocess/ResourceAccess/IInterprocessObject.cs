namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>A strongly-typed object shared across processes. Changes made by one process are immediately visible to all others.
///<para>The object is persisted to disk and survives process restarts and reboots. All reads and updates are atomic and protected by a cross-process mutex.</para>
///</summary>
///<remarks>It is invariant in <typeparamref name="T"/>, as <see cref="Replace"/> takes a <typeparamref name="T"/>.
/// The members that read and update it are on <see cref="IAwaitableProcessShared{TShared}"/>, which is covariant.</remarks>
public interface IInterprocessObject<T> : IAwaitableProcessShared<T> where T : class
{
   //review-naming: Compze.Threading.Interprocess.ResourceAccess, the namespace IInterprocessObject and its serializers came to from
   //   Compze.InterprocessObject: beside IAwaitableProcessShared<T>, which it extends, as Compze.Threading.ResourceAccess holds IShared<T>.

   ///<summary>Deletes the backing file under the object's mutex, including after this instance has been disposed.<br/>
   /// Every instance sees a new default once the object is created again.<br/>
   /// A file the operating system cannot delete remains in place and the deletion error propagates.</summary>
   void Delete();

   ///<summary>Writes <paramref name="value"/> as the object's value under its mutex, whether or not its current content can be read.<br/>
   /// Content that can't be read, which reads and updates report with <see cref="InterprocessObjectDeserializationException"/>, is first kept in a new file beside the object's file.<br/>
   /// Returns that file's full path, or null when nothing needed keeping: when the content could be read, or the object had been deleted.</summary>
   ///<remarks>It is how a consumer starts over after a read failed, once it knows that starting over is safe: only it knows what the object keeps.<br/>
   /// It is one step under the mutex, and publishes the value as an update does, so no other instance, in this process or another, finds the object missing or partly written.
   /// <see cref="Delete"/> and a new instance would take two steps, and a read between them would find no file.</remarks>
   ///<remarks>The kept file is named after the object's file, followed by <c>.unreadable-</c>, the time in UTC and a unique suffix, so no replacement overwrites a file an earlier one kept.
   /// Kept files stay until someone deletes them: <see cref="Delete"/> leaves them.</remarks>
#pragma warning disable CA1068 // Passing cancellation token around is standard practice in modern .NET while the timeout overrides are very rarely used. We don't want to force the common case to use named parameters.
   string? Replace(T value, CancellationToken cancellationToken = default, LockTimeout? timeout = null);
#pragma warning restore CA1068
}
