namespace Compze.Internals.SystemBX.IOBX;

public static class PathBX
{
   public static string ReplaceInvalidCharactersWith(string path, char replacement)
   {
      foreach(var invalidChar in Path.GetInvalidFileNameChars())
      {
         path = path.Replace(invalidChar, replacement);
      }

      return path;
   }
}
