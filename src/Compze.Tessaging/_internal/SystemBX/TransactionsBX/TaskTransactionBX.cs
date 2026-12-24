using System.Transactions;

namespace Compze.Tessaging._internal.SystemBX.TransactionsBX;

static class TaskTransactionBX
{
   extension(Task)
   {
      ///<summary>Runs <paramref name="work"/> on the thread pool, as <see cref="Task.Run(Func{Task})"/> does, but inside neither the caller's<br/>
      /// transaction nor any <see cref="TransactionScope"/> of the caller's. The work, and what it starts in its turn, inherits whatever<br/>
      /// else is ambient for the caller, such as the values of <see cref="AsyncLocal{T}"/>.</summary>
      ///<remarks>For work that outlives its caller. A <see cref="TransactionScope"/> that suppresses the ambient transaction is no substitute:<br/>
      /// whatever starts inside it inherits it, and once the scope has ended, reading <see cref="Transaction.Current"/> there can throw.</remarks>
      internal static Task RunOutsideTransactionScopeAsync(Func<Task> work) => Task.Run(() =>
      {
         LeaveInheritedTransactionScope();
         return work();
      }, CancellationToken.None);

      ///<summary>As <see cref="RunOutsideTransactionScopeAsync(Func{Task})"/>, for work that returns a result.</summary>
      internal static Task<TResult> RunOutsideTransactionScopeAsync<TResult>(Func<Task<TResult>> work) => Task.Run(() =>
      {
         LeaveInheritedTransactionScope();
         return work();
      }, CancellationToken.None);
   }

   ///<summary>Has the task that calls this forget the <see cref="TransactionScope"/> it inherited. It leaves the caller's scope alone.</summary>
   ///<remarks>
   /// - It never reads <see cref="Transaction.Current"/> first: that throws if the caller's scope has ended by now. Assigning it doesn't.<br/>
   /// - It runs on the new task's thread, never on the caller's: assigning it there breaks a scope of the caller's that doesn't flow with<br/>
   ///   async code, whose transaction then doesn't commit.</remarks>
   static void LeaveInheritedTransactionScope() => Transaction.Current = null;
}
