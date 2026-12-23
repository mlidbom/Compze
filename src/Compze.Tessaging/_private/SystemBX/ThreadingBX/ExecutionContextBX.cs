namespace Compze.Tessaging._private.SystemBX.ThreadingBX;

static class ExecutionContextBX
{
   extension(ExecutionContext)
   {
      ///<summary>Runs <paramref name="startWork"/>, which starts work on another thread, as <see cref="Task.Run(Func{Task})"/> does, and returns the<br/>
      /// work's task. The work inherits nothing of the caller's execution context: no ambient transaction, no<br/>
      /// <see cref="System.Transactions.TransactionScope"/> and no <see cref="AsyncLocal{T}"/> value. Nor does anything the work starts in its turn.</summary>
      ///<remarks>For work that outlives its caller, and for consumers' code that may leave something running. A<br/>
      /// <see cref="System.Transactions.TransactionScope"/> that suppresses the ambient transaction is no substitute: whatever starts inside<br/>
      /// it inherits it, and once the scope has ended, reading <see cref="System.Transactions.Transaction.Current"/> there can throw.</remarks>
      ///<remarks>What <paramref name="startWork"/> does on the calling thread still runs in the caller's context.</remarks>
      internal static Task RunWithFlowSuppressedAsync(Func<Task> startWork)
      {
         if(ExecutionContext.IsFlowSuppressed()) return startWork();
         using(ExecutionContext.SuppressFlow()) return startWork();
      }
   }
}
