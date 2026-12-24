using Compze.Tessaging._internal.SystemBX.TransactionsBX;

namespace Compze.Tessaging._private.SystemBX.ThreadingBX;

static class ExecutionContextBX
{
   extension(ExecutionContext)
   {
      ///<summary>Runs <paramref name="startWork"/>, which starts work on another thread, as <see cref="Task.Run(Func{Task})"/> does, and returns the<br/>
      /// work's task. The work inherits nothing of the caller's execution context: no ambient transaction, no<br/>
      /// <see cref="System.Transactions.TransactionScope"/> and no <see cref="AsyncLocal{T}"/> value. Nor does anything the work starts in its turn.</summary>
      ///<remarks>For work that must be isolated from its caller altogether, such as the dispatch of what the caller published. Work that must<br/>
      /// only be outside the caller's transaction runs in <see cref="TaskTransactionBX.RunOutsideTransactionScopeAsync(Func{Task})"/>.</remarks>
      ///<remarks>What <paramref name="startWork"/> does on the calling thread still runs in the caller's context.</remarks>
      internal static Task RunWithFlowSuppressedAsync(Func<Task> startWork)
      {
         if(ExecutionContext.IsFlowSuppressed()) return startWork();
         using(ExecutionContext.SuppressFlow()) return startWork();
      }
   }
}
