using System.Diagnostics.CodeAnalysis;
using Compze.Internals.SystemCE.IOCE;
using Compze.Threading.Interprocess.ResourceAccess._private;

namespace Compze.Threading.Interprocess.ResourceAccess;

public partial interface IInterprocessObject
{
   private sealed class Implementation<TObject> : IInterprocessObject<TObject> where TObject : class
   {
      readonly InterprocessObjectFile _file;
      readonly IInterprocessObjectSerializer<TObject> _serializer;
      readonly Func<IAwaitableMutex> _openMutex;

      public Implementation(string name, bool isGlobal, DirectoryInfo directory, int maxBytes, IInterprocessObjectSerializer<TObject> serializer, Func<TObject> createDefault, LockTimeout? lockTimeout = null, WaitTimeout? waitTimeout = null)
      {
         _serializer = serializer;
         var fileName = PathCE.ReplaceInvalidCharactersWith(name, '_');
         _file = new InterprocessObjectFile(directory.File(fileName + ".mmf"), maxBytes);
         //review: the mutex is named by the name alone, while the file and the signal live in the directory. Two objects of one name in
         //   different directories, such as a sandbox's endpoint registry beside the real one, are separate files but share one lock,
         //   so each waits on the other's updates. Name the mutex by the directory too? Found by reading, for the Claude tooling's Cloyd
         //   (Claude, 2026-11-20).
         _openMutex = isGlobal
            ? () => IAwaitableMutex.Global(fileName, directory, lockTimeout, waitTimeout)
            : () => IAwaitableMutex.Local(fileName, directory, lockTimeout, waitTimeout);
         Mutex = _openMutex();

         try
         {
            Mutex.Update(() => _file.CreateIfMissing(() => serializer.Serialize(createDefault())));
         }
         catch
         {
            Mutex.Dispose();
            throw;
         }
      }

      public IAwaitableCriticalSection CriticalSection => Mutex;
      public IAwaitableMutex Mutex { get; }

      public TResult Read<TResult>(Func<TObject, TResult> read, CancellationToken cancellationToken = default, LockTimeout? timeout = null)
      {
         using(Mutex.TakeReadLock(cancellationToken, timeout))
         {
            return read(Load());
         }
      }

      public TResult ReadWhen<TResult>(Func<TObject, bool> condition, Func<TObject, TResult> read, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         using(Mutex.TakeReadLockWhen(() => condition(loaded = Load()), cancellationToken, waitTimeout: timeout))
         {
            return read(loaded!);
         }
      }

      public TResult Update<TResult>(Func<TObject, TResult> update, CancellationToken cancellationToken = default, LockTimeout? timeout = null)
      {
         using(Mutex.TakeUpdateLock(cancellationToken, timeout))
         {
            var instance = Load();
            var result = update(instance);
            Save(instance);
            return result;
         }
      }

      public TResult UpdateWhen<TResult>(Func<TObject, bool> condition, Func<TObject, TResult> update, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         using(Mutex.TakeUpdateLockWhen(() => condition(loaded = Load()), cancellationToken, waitTimeout: timeout))
         {
            var result = update(loaded!);
            Save(loaded!);
            return result;
         }
      }

      public bool TryReadWhen<TResult>(Func<TObject, bool> condition, Func<TObject, TResult> read, [MaybeNullWhen(false)] out TResult result, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         using var readLock = Mutex.TryTakeReadLockWhen(() => condition(loaded = Load()), cancellationToken, waitTimeout: timeout);
         if(readLock == null)
         {
            result = default;
            return false;
         }

         result = read(loaded!);
         return true;
      }

      public bool TryUpdateWhen(Func<TObject, bool> condition, Action<TObject> update, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         using var updateLock = Mutex.TryTakeUpdateLockWhen(() => condition(loaded = Load()), cancellationToken, waitTimeout: timeout);
         if(updateLock == null) return false;
         update(loaded!);
         Save(loaded!);
         return true;
      }

      public bool TryAwait(Func<TObject, bool> condition, CancellationToken cancellationToken = default, WaitTimeout? timeout = null) =>
         Mutex.TryAwait(() => condition(Load()), cancellationToken, waitTimeout: timeout);

      public Task<TResult> ReadWhenAsync<TResult>(Func<TObject, bool> condition, Func<TObject, TResult> read, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         return Mutex.ReadWhenAsync(() => condition(loaded = Load()), () => read(loaded!), cancellationToken, waitTimeout: timeout);
      }

      public Task<TResult> UpdateWhenAsync<TResult>(Func<TObject, bool> condition, Func<TObject, TResult> update, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         return Mutex.UpdateWhenAsync(() => condition(loaded = Load()), UpdateAndSaveTheLoadedObject, cancellationToken, waitTimeout: timeout);

         TResult UpdateAndSaveTheLoadedObject()
         {
            var result = update(loaded!);
            Save(loaded!);
            return result;
         }
      }

      public Task<bool> TryUpdateWhenAsync(Func<TObject, bool> condition, Action<TObject> update, CancellationToken cancellationToken = default, WaitTimeout? timeout = null)
      {
         TObject? loaded = null;
         return Mutex.TryUpdateWhenAsync(() => condition(loaded = Load()), UpdateAndSaveTheLoadedObject, cancellationToken, waitTimeout: timeout);

         void UpdateAndSaveTheLoadedObject()
         {
            update(loaded!);
            Save(loaded!);
         }
      }

      public Task<bool> TryAwaitAsync(Func<TObject, bool> condition, CancellationToken cancellationToken = default, WaitTimeout? timeout = null) =>
         Mutex.TryAwaitAsync(() => condition(Load()), cancellationToken, waitTimeout: timeout);

      public void Delete()
      {
         using var mutex = _openMutex();
         mutex.Update(_file.Delete);
      }

      public string? Replace(TObject value, CancellationToken cancellationToken = default, LockTimeout? timeout = null)
      {
         var content = _serializer.Serialize(value);
         return Mutex.Update(WriteTheContent, cancellationToken, timeout);

         string? WriteTheContent()
         {
            if(HoldsBytesThatCannotBeRead()) return _file.WriteKeepingTheCommittedBytes(content);
            _file.Write(content);
            return null;
         }
      }

      public void Dispose() => Mutex.Dispose();

      bool HoldsBytesThatCannotBeRead()
      {
         if(!_file.Exists) return false;
         try
         {
            Load();
            return false;
         }
         catch(InterprocessObjectDeserializationException)
         {
            return true;
         }
      }

      void Save(TObject instance) => _file.Write(_serializer.Serialize(instance));

      TObject Load()
      {
         var data = _file.Read();
         try
         {
            return _serializer.Deserialize(data);
         }
         catch(Exception exception)
         {
            throw new InterprocessObjectDeserializationException(_file.FilePath, exception);
         }
      }
   }
}
