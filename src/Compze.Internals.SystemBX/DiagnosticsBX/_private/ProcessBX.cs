using System.Diagnostics;

namespace Compze.Internals.SystemBX.DiagnosticsBX._private;

static class ProcessBX
{
   extension(Process @this)
   {
      internal ProcessIdentity? Identity
      {
         get
         {
            try
            {
               return new ProcessIdentity(@this.Id, @this.StartTime);
            }
            catch(InvalidOperationException) //The process has exited.
            {
               return null;
            }
         }
      }
   }
}
