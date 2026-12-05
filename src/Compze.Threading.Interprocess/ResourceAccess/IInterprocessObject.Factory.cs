namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>Factory for creating <see cref="IInterprocessObject{T}"/> instances — strongly-typed objects shared across processes via files.</summary>
public partial interface IInterprocessObject
{
   ///<summary>Creates a new <see cref="IInterprocessObject{T}"/> whose identity is <paramref name="file"/>, which holds its state: every process on the<br/>
   /// machine, whichever user's and in whichever login session, that opens an object over the same file shares it. The file's folder must exist.<br/>
   /// Different files are different objects.
   ///<para><b>WARNING:</b> <paramref name="maxBytes"/> is a hard ceiling in bytes. If the serialized object exceeds this size, writes will throw <see cref="InvalidOperationException"/>.
   /// Both the committed and the staging file reserve <paramref name="maxBytes"/> plus an eight-byte header. A write needs room for both.</para>
   ///<para>Set it above the largest serialized value the object will hold.</para>
   ///</summary>
   ///<remarks>The object keeps more files beside <paramref name="file"/>, named after it: its signal, in <c>{file}.signal</c>, the value it stages<br/>
   /// before publishing it, in <c>{file}.pending</c>, and any content <see cref="IInterprocessObject{T}.ReplaceIfUnreadable"/> keeps. Whoever deletes the<br/>
   /// file's folder deletes them too.</remarks>
   ///<remarks>Its <see cref="IAwaitableProcessShared{TShared}.Mutex"/> is the <see cref="IAwaitableMutex"/> whose identity is <c>{file}.signal</c>: see<br/>
   /// <see cref="IAwaitableMutex.Global"/> for what makes two spellings one file, and who can share it.</remarks>
   ///<remarks>An earlier version of Compze.Threading.Interprocess locks the file by another mutex, so the two versions refuse each other's files, with<br/>
   /// an <see cref="InterprocessObjectDeserializationException"/> from this version. Give the object a file that no earlier version opens.</remarks>
   public static IInterprocessObject<T> NewGlobal<T>(FileInfo file, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault, int maxBytes, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null) where T : class
      => new Implementation<T>(file, maxBytes, serializer, createDefault, lockTimeout, waitTimeout);
}
