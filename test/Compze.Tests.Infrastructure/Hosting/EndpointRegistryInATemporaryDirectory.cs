using Compze.Hosting.SameMachine;
using Compze.Tests.Infrastructure.FileSystem;
using Compze.Threading.Interprocess;

namespace Compze.Tests.Infrastructure.Hosting;

///<summary>A real <see cref="InterprocessEndpointRegistry"/> isolated from every other test, in a <see cref="TemporaryDirectory"/> of its own.<br/>
/// Disposing it disposes the registry and deletes the directory, with the registry's files. Specifications can hold its mutex or damage its file<br/>
/// to simulate an external failure.</summary>
public sealed class EndpointRegistryInATemporaryDirectory : IDisposable
{
   readonly TemporaryDirectory _temporaryDirectory = new();

   readonly TimeProvider _clock;

   public EndpointRegistryInATemporaryDirectory() : this(TimeProvider.System) {}

   ///<summary>All instances of this registry share <paramref name="clock"/> for their waits and hand-overs.</summary>
   public EndpointRegistryInATemporaryDirectory(TimeProvider clock)
   {
      _clock = clock;
      Registry = OpenAnotherInstance();
   }

   public DirectoryInfo Directory => _temporaryDirectory.Directory;

   public InterprocessEndpointRegistry Registry { get; }

   public FileInfo BackingFile => BackingFileIn(Directory);

   ///<summary>Another instance of <see cref="Registry"/>, opened on its name and directory as another process would open it.<br/>
   /// The caller disposes it, before this is disposed.</summary>
   public InterprocessEndpointRegistry OpenAnotherInstance() => InterprocessEndpointRegistry.OpenOrCreate(Directory.Name, Directory, _clock);

   static FileInfo BackingFileIn(DirectoryInfo directory) => directory.EnumerateFiles("*.mmf", SearchOption.AllDirectories).Single();

   ///<summary>The mutex of the registry in <paramref name="directory"/>: the <see cref="IAwaitableMutex"/> over its file's signal, <c>{file}.signal</c>.</summary>
   public static IAwaitableMutex OpenMutexIn(DirectoryInfo directory) => IAwaitableMutex.Global(new FileInfo($"{BackingFileIn(directory).FullName}.signal"));

   ///<summary>Overwrites the start of the registry's file, under its mutex, so that no process can read the registry any more:<br/>
   /// the external failure of a file damaged by something else. Returns the file's bytes as damaged.</summary>
   public byte[] DamageItsFile()
   {
      var file = BackingFile;
      using var mutex = OpenMutexIn(Directory);
      return mutex.Update(() =>
      {
         using(var stream = file.Open(FileMode.Open, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete))
            stream.Write([1, 0, 0, 0, 0xff]);
         return BytesOfItsFile();
      });
   }

   ///<summary>The bytes of the registry's file, read while the registry holds the file open, shared for reading and writing.</summary>
   public byte[] BytesOfItsFile()
   {
      using var stream = BackingFile.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      var bytes = new byte[stream.Length];
      stream.ReadExactly(bytes);
      return bytes;
   }

   public void Dispose()
   {
      Registry.Dispose();
      _temporaryDirectory.Dispose();
   }
}
