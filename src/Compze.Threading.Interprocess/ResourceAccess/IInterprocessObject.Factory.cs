using Compze.Threading.Interprocess.ResourceAccess._private;

namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>Factory for creating <see cref="IInterprocessObject{T}"/> instances — strongly-typed objects shared across processes via files.</summary>
public partial interface IInterprocessObject
{
   ///<summary>The version of the format this version of Compze.Threading.Interprocess keeps an object's file in. Versions of different formats<br/>
   /// refuse each other's files, with an <see cref="InterprocessObjectDeserializationException"/>. So an object shared with applications built<br/>
   /// against other versions gets a file named by it, such as <c>state_f{FileFormatVersion}.mmf</c>: each format then has a file of its own.</summary>
   ///<remarks>It is read when the application runs, so it is the format of the version the application runs on, which may be newer than the<br/>
   /// version it was built against. It changes only when the format does, not with every version.</remarks>
   public static int FileFormatVersion => InterprocessObjectFile.FormatVersion;

   ///<summary>Creates a new <see cref="IInterprocessObject{T}"/> whose identity is <paramref name="file"/>, which holds its state: every process on the<br/>
   /// machine, whichever user's and in whichever login session, that opens an object over the same file shares it. The file's folder must exist.<br/>
   /// Different files are different objects.
   ///<para><b>WARNING:</b> <paramref name="maxBytes"/> is a hard ceiling in bytes. If the serialized object exceeds this size, writes will throw <see cref="InvalidOperationException"/>.
   /// The file reserves room for two values of <paramref name="maxBytes"/>, plus a 16-byte header: the committed value, and the next one an update writes.
   /// An instance given more room than the file has grows it.</para>
   ///<para>Set it above the largest serialized value the object will hold.</para>
   ///</summary>
   ///<remarks>Each instance keeps <paramref name="file"/> open and mapped into memory until it is disposed, so its reads and updates open no file. Another<br/>
   /// program that opens the file while an instance has it open must share it for reading and writing, with <see cref="FileShare.ReadWrite"/>.</remarks>
   ///<remarks>The object keeps more files beside <paramref name="file"/>, named after it: its signal, in <c>{file}.signal</c>, the file it stages<br/>
   /// before creating <paramref name="file"/> or replacing content in a format it can't read, in <c>{file}.pending</c>, and any content<br/>
   /// <see cref="IInterprocessObject{T}.ReplaceIfUnreadable"/> keeps. Whoever deletes the file's folder deletes them too.</remarks>
   ///<remarks>Its <see cref="IAwaitableProcessShared{TShared}.Mutex"/> is the <see cref="IAwaitableMutex"/> whose identity is <c>{file}.signal</c>: see<br/>
   /// <see cref="IAwaitableMutex.Global"/> for what makes two spellings one file, and who can share it.</remarks>
   ///<remarks>An earlier version of Compze.Threading.Interprocess locks the file by another mutex, so the two versions refuse each other's files, with<br/>
   /// an <see cref="InterprocessObjectDeserializationException"/> from this version. Give the object a file that no earlier version opens.</remarks>
   public static IInterprocessObject<T> NewGlobal<T>(FileInfo file, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault, int maxBytes, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null) where T : class
      => new Implementation<T>(file, maxBytes, serializer, createDefault, lockTimeout, waitTimeout);
}
