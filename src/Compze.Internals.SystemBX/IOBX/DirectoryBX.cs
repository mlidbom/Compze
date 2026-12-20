namespace Compze.Internals.SystemBX.IOBX;

public partial class DirectoryBX : FileSystemInfoBX
{
   //refactor: Nothing uses IOBX, DirectoryBX with its StandardDirectories, FileSystemInfoBX, DirectoryInfoBX, IBinaryFile and PathBX:
   //   the BCL's DirectoryInfo and Path do the job. They are public, so removing them waits for Magnus's word.
#pragma warning disable CA1024 // Use properties. No, because that would imply that it is part of the instance state and that changing properties in it would change instance state.
   public DirectoryInfo GetDirectoryInfo() => new(AbsolutePath);
#pragma warning restore CA1024 // Use properties

   public DirectoryBX(DirectoryInfo directoryInfo) : base(directoryInfo){}

   public DirectoryBX GetOrCreateDirectory(string subDirectory)
   {
      if(TryGetSubDirector(subDirectory) is {} subdirectory)
      {
         return new DirectoryBX(subdirectory);
      }

      return new DirectoryBX(GetDirectoryInfo().CreateSubdirectory(subDirectory));
   }

   DirectoryInfo? TryGetSubDirector(string name) => GetDirectoryInfo().GetDirectories().SingleOrDefault(it => it.Name == name);
}
