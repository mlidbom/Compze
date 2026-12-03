namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>A strongly-typed object shared across processes. Changes made by one process are immediately visible to all others.
///<para>The object is persisted to disk and survives process restarts and reboots. All reads and updates are atomic and protected by a cross-process mutex.</para>
///</summary>
///<remarks>It is invariant in <typeparamref name="T"/>, as <see cref="ReplaceIfUnreadable"/> takes a <typeparamref name="T"/>.
/// The members that read and update it are on <see cref="IAwaitableProcessShared{TShared}"/>, which is covariant.</remarks>
public interface IInterprocessObject<T> : IAwaitableProcessShared<T> where T : class
{
   //review-naming: Compze.Threading.Interprocess.ResourceAccess, the namespace IInterprocessObject and its serializers came to from
   //   Compze.InterprocessObject: beside IAwaitableProcessShared<T>, which it extends, as Compze.Threading.ResourceAccess holds IShared<T>.

   ///<summary>Deletes the backing file under the object's mutex, including after this instance has been disposed.<br/>
   /// Every instance sees a new default once the object is created again.<br/>
   /// A file the operating system cannot delete remains in place and the deletion error propagates.</summary>
   void Delete();

   ///<summary>Writes <paramref name="value"/> as the object's value under its mutex, only if its current content can't be read:
   /// reads and updates report such content with <see cref="InterprocessObjectDeserializationException"/>.<br/>
   /// The content that can't be read is first kept in a new file beside the object's file, and the method returns that file's full path.<br/>
   /// When the content can be read, it writes nothing and returns null, so null always means nothing was written.</summary>
   ///<remarks>It is how a consumer starts over after a read failed, once it knows that starting over is safe: only it knows what the object keeps.<br/>
   /// Several processes may fail to read the object at once and each start over: the first writes its value,
   /// and the others find content they can read, so they write nothing over it nor over the updates made since. To write over content that can be read, update the object.<br/>
   /// It is one step under the mutex, and publishes the value as an update does, so no other instance, in this process or another, finds the object missing or partly written.
   /// <see cref="Delete"/> and a new instance would take two steps, and a read between them would find no file.</remarks>
   ///<remarks>A deleted object holds no content that can't be read, so it writes nothing and returns null: the object stays deleted until a new instance creates it again.<br/>
   /// The kept file is named after the object's file, followed by <c>.unreadable-</c>, the time in UTC and a unique suffix, so no replacement overwrites a file an earlier one kept.
   /// Kept files stay until someone deletes them: <see cref="Delete"/> leaves them.</remarks>
#pragma warning disable CA1068 // Passing cancellation token around is standard practice in modern .NET while the timeout overrides are very rarely used. We don't want to force the common case to use named parameters.
   string? ReplaceIfUnreadable(T value, CancellationToken cancellationToken = default, LockTimeout? timeout = null);
#pragma warning restore CA1068
}
