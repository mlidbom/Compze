using Compze.DbPool._private;

namespace Compze.DbPool.InternalSpecifications.DbPoolMachineWideState_;

///<summary>A <see cref="DbPoolMachineWideState"/> that no other test, and no other test run, reserves in: of a name of its own, in a folder of its<br/>
/// own, which disposing it deletes.</summary>
sealed class AStateOfItsOwn : IDisposable
{
   internal DirectoryInfo Directory { get; } = System.IO.Directory.CreateTempSubdirectory("compze-dbpool-specification-");

   internal AStateOfItsOwn(int maximumNumberOfDatabases, TimeSpan patienceWithNoFreeDatabase) =>
      State = OpenIn(Directory, maximumNumberOfDatabases, patienceWithNoFreeDatabase);

   ///<summary>Opens the same <see cref="DbPoolMachineWideState"/> in a second process given the fixture's <see cref="Directory"/>.</summary>
   internal static DbPoolMachineWideState OpenIn(DirectoryInfo directory, int maximumNumberOfDatabases, TimeSpan patienceWithNoFreeDatabase) =>
      new(directory.Name, maximumNumberOfDatabases, patienceWithNoFreeDatabase, directory);

   internal DbPoolMachineWideState State { get; }

   public void Dispose()
   {
      State.Dispose();
      Directory.Delete(recursive: true);
   }
}
