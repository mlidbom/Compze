using System.Collections.Concurrent;
using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE;
using static Compze.Contracts.Contract;

namespace Compze.DependencyInjection._internal;

///<summary>The unit of work that began each ambient transaction, found from the transaction alone: so that code deep in a unit of<br/>
/// work, such as a taggregate store reached through a reference a caller holds, works in its scope without being handed it.</summary>
///<remarks>Only a unit of work that began its transaction is kept: one that joined an ambient transaction has a scope that ends<br/>
/// before the transaction commits, so work deferred to the commit can't run in it.</remarks>
///<remarks>A unit of work is kept for as long as it runs, until after its transaction has committed or rolled back. That is longer<br/>
/// than its transaction lasts when the transaction aborts before the unit of work ends, as when the unit of work outlives the<br/>
/// transaction's timeout, so the unit of work is still found from the transaction then: what it does next can be told that its<br/>
/// transaction has aborted, and a transaction for which none is found is one that no unit of work began.</remarks>
static class AmbientUnitOfWork
{
   static readonly ConcurrentDictionary<string, IUnitOfWorkResolver> UnitsOfWorkByTransaction = new();

   ///<summary>The unit of work that began <paramref name="transaction"/>, while it runs, if ExecuteUnitOfWork began it.</summary>
   internal static IUnitOfWorkResolver? Of(Transaction transaction) => UnitsOfWorkByTransaction.GetValueOrDefault(KeyOf(transaction));

   ///<summary>Records <paramref name="unitOfWork"/> as the one that began the ambient transaction, until the registration it returns<br/>
   /// is disposed, as the unit of work's run ends.</summary>
   internal static IDisposable Began(IUnitOfWorkResolver unitOfWork)
   {
      var key = KeyOf(Transaction.Current!);
      Invariant.Assert(UnitsOfWorkByTransaction.TryAdd(key, unitOfWork), () => $"A unit of work is already registered as the one that began the transaction {key}.");
      return new Disposable(() => UnitsOfWorkByTransaction.TryRemove(key, out _));
   }

   static string KeyOf(Transaction transaction) => transaction.TransactionInformation.LocalIdentifier;
}
