namespace Compze.Threading.Interprocess.ResourceAccess;

///<summary>Factory for creating <see cref="IInterprocessObject{T}"/> instances — strongly-typed objects shared across processes via files.</summary>
public partial interface IInterprocessObject
{
   ///<summary>Creates a new <see cref="IInterprocessObject{T}"/> backed by a file, synchronized with a global cross-process mutex.
   ///<para><b>WARNING:</b> <paramref name="maxBytes"/> is a hard ceiling in bytes. If the serialized object exceeds this size, writes will throw <see cref="InvalidOperationException"/>.
   /// Both the committed and the staging file reserve <paramref name="maxBytes"/> plus a length header. A write needs room for both.</para>
   ///<para>Set it above the largest serialized value the object will hold.</para>
   ///</summary>
   public static IInterprocessObject<T> NewGlobal<T>(string name, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault, int maxBytes, DirectoryInfo directory, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null) where T : class
      => CreateInternal(name, isGlobal: true, serializer, createDefault, maxBytes, directory, lockTimeout, waitTimeout);

   ///<summary>Creates a new <see cref="IInterprocessObject{T}"/> backed by a file, synchronized with a session-local cross-process mutex.</summary>
   public static IInterprocessObject<T> NewLocal<T>(string name, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault, int maxBytes, DirectoryInfo directory, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null) where T : class
      => CreateInternal(name, isGlobal: false, serializer, createDefault, maxBytes, directory, lockTimeout, waitTimeout);

   private static IInterprocessObject<T> CreateInternal<T>(string name, bool isGlobal, IInterprocessObjectSerializer<T> serializer, Func<T> createDefault, int maxBytes, DirectoryInfo directory, LockTimeout? lockTimeout, WaitTimeout? waitTimeout) where T : class
      => new Implementation<T>(name, isGlobal, directory, maxBytes, serializer, createDefault, lockTimeout, waitTimeout);
}
