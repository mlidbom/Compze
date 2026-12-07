namespace Compze.Teventive.MemoryImageStateStore._private.Files;

///<summary>File operations tried again while another program holds the file: on Windows a virus scanner, an indexer or an editor can open a<br/>
/// file just written, for a moment.</summary>
static class Retried
{
   const int Attempts = 20;
   static readonly TimeSpan PauseBetweenAttempts = TimeSpan.FromMilliseconds(100);
   const int SharingViolation = unchecked((int)0x80070020);
   const int LockViolation = unchecked((int)0x80070021);

   ///<summary>Runs <paramref name="fileOperation"/>, trying again for about two seconds while another program holds the file.</summary>
   internal static void WhileAnotherProgramHoldsTheFile(Action fileOperation)
   {
      for(var attempt = 1;; attempt++)
      {
         try
         {
            fileOperation();
            return;
         }
         catch(Exception exception) when(attempt < Attempts && IsHeldByAnotherProgram(exception))
         {
            Thread.Sleep(PauseBetweenAttempts);
         }
      }

      static bool IsHeldByAnotherProgram(Exception exception) =>
         exception is UnauthorizedAccessException or IOException { HResult: SharingViolation or LockViolation };
   }
}
