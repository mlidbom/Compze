using Compze.Hosting.SameMachine;
using Compze.Threading.Interprocess;

namespace Compze.Tests.Integration.SameMachine;

///<summary>A real registry isolated from every other test. Specifications can hold its mutex or damage its file to simulate an external failure.</summary>
sealed class EndpointRegistryInATemporaryDirectory : IDisposable
{
   internal DirectoryInfo Directory { get; } = System.IO.Directory.CreateTempSubdirectory();
   internal InterprocessEndpointRegistry Registry { get; }
   internal FileInfo BackingFile => BackingFileIn(Directory);

   internal EndpointRegistryInATemporaryDirectory() => Registry = InterprocessEndpointRegistry.OpenOrCreate(Directory.Name, Directory);

   static FileInfo BackingFileIn(DirectoryInfo directory) => directory.EnumerateFiles("*.mmf", SearchOption.AllDirectories).Single();

   ///<summary>The registry's mutex: the <see cref="IAwaitableMutex"/> over its file's signal, <c>{file}.signal</c>.</summary>
   internal static IAwaitableMutex OpenMutexIn(DirectoryInfo directory) => IAwaitableMutex.Global(new FileInfo($"{BackingFileIn(directory).FullName}.signal"));

   ///<summary>Overwrites the start of the registry's file, under its mutex, so that no process can read the registry any more:<br/>
   /// the external failure of a file damaged by something else. Returns the file's bytes as damaged.</summary>
   internal byte[] DamageItsFile()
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
   internal byte[] BytesOfItsFile()
   {
      using var stream = BackingFile.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
      var bytes = new byte[stream.Length];
      stream.ReadExactly(bytes);
      return bytes;
   }

   public void Dispose()
   {
      Registry.Dispose();
      Directory.Delete(recursive: true);
   }
}
