using System.Transactions;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Internals.SystemCE.TransactionsCE;

///<summary>Work that a transaction's participants register to do asynchronously just before it commits: after the asynchronous unit<br/>
/// of work that began the transaction has done its own work, and before it commits, holding no thread while it waits, as<br/>
/// <see cref="Transaction"/> lets nothing do as it commits. <see cref="TransactionScopeCe.ExecuteAsync(Func{Task},TransactionScopeOption)"/><br/>
/// and its other asynchronous forms do it, when their scope began the transaction rather than joined one.</summary>
///<remarks>A transaction that no such scope commits, such as one that a synchronous unit of work or a caller's own<br/>
/// <see cref="TransactionScope"/> commits, never does the work. So a participant that registers work must do whatever of it is<br/>
/// left as the transaction prepares, as a <see cref="VolatileTransactionParticipant"/> that enlists with<br/>
/// <see cref="EnlistmentOptions.EnlistDuringPrepareRequired"/> can.<br/>
/// Work that fails aborts the transaction: the scope throws a <see cref="TransactionAbortedException"/> whose inner exception is<br/>
/// the failure, and the transaction rolls back.</remarks>
public static class AsyncWorkBeforeCommit
{
   //review-naming: AsyncWorkBeforeCommit, its Register and DoAsync, chosen by Claude, 2026-12-14.

   static readonly IThreadShared<Dictionary<string, Queue<Func<Task>>>> ByTransaction = IThreadShared.New(new Dictionary<string, Queue<Func<Task>>>());

   ///<summary>Registers <paramref name="work"/> for <paramref name="transaction"/> to do asynchronously just before it commits, after<br/>
   /// the work registered before it.</summary>
   public static void Register(Transaction transaction, Func<Task> work)
   {
      var transactionIdentifier = transaction.TransactionInformation.LocalIdentifier;
      var isTheFirstForTheTransaction = ByTransaction.Locked(byTransaction =>
      {
         var isTheFirst = !byTransaction.TryGetValue(transactionIdentifier, out var works);
         if(isTheFirst) byTransaction.Add(transactionIdentifier, works = new Queue<Func<Task>>());
         works!.Enqueue(work);
         return isTheFirst;
      });

      if(isTheFirstForTheTransaction) transaction.TransactionCompleted += (_, _) => ByTransaction.Locked(it => it.Remove(transactionIdentifier));
   }

   ///<summary>Does the work registered for <paramref name="transaction"/>, one after another in the order registered, including work<br/>
   /// registered meanwhile.</summary>
   internal static async Task DoAsync(Transaction transaction)
   {
      var transactionIdentifier = transaction.TransactionInformation.LocalIdentifier;
      while(ByTransaction.Locked(byTransaction => byTransaction.TryGetValue(transactionIdentifier, out var works) && works.Count > 0 ? works.Dequeue() : null) is {} work)
         await work().caf();
   }
}
