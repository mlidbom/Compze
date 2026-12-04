using System.Diagnostics;

namespace Compze.Threading.Specifications.TestInfrastructure;

static class DirectoryUsedByAChildProcess
{
   ///<summary>Windows can still report a sharing violation deleting a file after the child has exited.
   /// Give the open handle time to close. A persistent sharing violation reaches xUnit with its file path.</summary>
   internal static async Task DeleteAsync(DirectoryInfo directory, TimeSpan patience)
   {
      const int sharingViolation = unchecked((int)0x80070020);
      var waiting = Stopwatch.StartNew();
      while(true)
      {
         try
         {
            directory.Delete(recursive: true);
            return;
         }
         catch(IOException exception) when(exception.HResult == sharingViolation && waiting.Elapsed < patience)
         {
            await Task.Delay(50);
         }
      }
   }
}
