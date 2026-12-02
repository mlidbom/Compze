using Compze.Hosting.SameMachine;
using Compze.Threading.Interprocess;

namespace Compze.Tests.Integration.SameMachine;

///<summary>A real registry isolated from every other test. Specifications can hold its mutex or damage its file to simulate an external failure.</summary>
sealed class EndpointRegistryInATemporaryDirectory : IDisposable
{
   internal DirectoryInfo Directory { get; } = System.IO.Directory.CreateTempSubdirectory();
   internal InterprocessEndpointRegistry Registry { get; }
   internal FileInfo BackingFile => BackingFileIn(Directory);

   internal EndpointRegistryInATemporaryDirectory() => Registry = InterprocessEndpointRegistry.OpenOrCreateSessionLocal(Directory.Name, Directory);

   static FileInfo BackingFileIn(DirectoryInfo directory) => directory.EnumerateFiles("*.mmf", SearchOption.AllDirectories).Single();

   internal static IAwaitableMutex OpenMutexIn(DirectoryInfo directory)
   {
      var file = BackingFileIn(directory);
      return IAwaitableMutex.Local(Path.GetFileNameWithoutExtension(file.Name), file.Directory!);
   }

   public void Dispose()
   {
      Registry.Dispose();
      Directory.Delete(recursive: true);
   }
}
