namespace Compze.Internals.SystemBX.IOBX;

public partial class DirectoryBX
{

   public static class StandardDirectories
   {
      static DirectoryBX GetStandardDirectory(Environment.SpecialFolder folder)
      {
         var path = Environment.GetFolderPath(folder);
         var directoryInfo = new DirectoryInfo(path);
         return new DirectoryBX(directoryInfo);
      }

      public static DirectoryBX LocalApplicationData => GetStandardDirectory(Environment.SpecialFolder.LocalApplicationData);
   }
}
