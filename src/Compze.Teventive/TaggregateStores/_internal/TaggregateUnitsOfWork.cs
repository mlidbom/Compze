using System.Collections.Concurrent;
using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Internals.TransactionsBX;
using Compze.UnitOfWork;
using Compze.Internals.UnitOfWork;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>The <see cref="TaggregateUnitOfWork"/> of each transaction that is changing taggregates of a container's stores, so that<br/>
/// the updater, references and indexes all find the ambient one from the ambient transaction alone.</summary>
sealed class TaggregateUnitsOfWork
{
   readonly ConcurrentDictionary<string, Lazy<TaggregateUnitOfWork>> _unitsOfWorkByTransaction = new();

   ///<summary>A read inside a Compze unit of work participates from its first call, including while its store is restoring
   /// a read-only instance. A read outside such a unit of work uses the committed taggregates.</summary>
   ///<remarks>A read inside a unit of work whose transaction has aborted throws a <see cref="TransactionAbortedException"/>: see <see cref="Begin"/>.</remarks>
   internal TaggregateUnitOfWork? FindOrCreateReadUnitOfWork()
   {
      if(Transaction.Current is not {} transaction) return null;
      var key = GetTransactionKey(transaction);
      if(_unitsOfWorkByTransaction.TryGetValue(key, out var existing)) return existing.Value;
      return IUnitOfWorkResolver.FindManaging(transaction) is {} unitOfWork ? Begin(key, unitOfWork, transaction) : null;
   }

   ///<summary>The taggregate unit of work of the ambient transaction, begun now if it has none yet. It belongs to the unit of work<br/>
   /// that began the transaction, whose scope lives until the transaction completes, so that it can dispatch tevents for as long<br/>
   /// as taggregates can be changed in the transaction, whichever scope changes them.</summary>
   internal TaggregateUnitOfWork GetOrCreateAmbientUnitOfWork()
   {
      var ambientTransaction = Transaction.Current;
      State.Assert(ambientTransaction != null,
                   () => "Taggregates are changed inside a unit of work, and there is no ambient transaction. Run the work through ExecuteUnitOfWork.");
      var key = GetTransactionKey(ambientTransaction);
      if(_unitsOfWorkByTransaction.TryGetValue(key, out var existing)) return existing.Value;

      var unitOfWork = IUnitOfWorkResolver.FindManaging(ambientTransaction);
      State.Assert(unitOfWork != null,
                   () => "Taggregates are changed in an ambient transaction that no ExecuteUnitOfWork began. " +
                         "Start the unit of work outside any transaction so its scope stays open for tevent dispatch through commit.");
      return Begin(key, unitOfWork, ambientTransaction);
   }

   ///<summary>The taggregate unit of work of <paramref name="transaction"/>, which <paramref name="unitOfWork"/> began, begun now.</summary>
   ///<remarks>Throws a <see cref="TransactionAbortedException"/> when <paramref name="transaction"/> has aborted before<br/>
   /// <paramref name="unitOfWork"/> ended, as it does when the unit of work outlives the transaction's timeout. The transaction's<br/>
   /// completion ended the taggregate unit of work it had and released what that held, so the unit of work reads and changes no<br/>
   /// more taggregates.</remarks>
   TaggregateUnitOfWork Begin(string key, IUnitOfWorkResolver unitOfWork, Transaction transaction)
   {
      ThrowIfTransactionAborted(transaction);
      //todo: With two containers in one transaction, the unit of work that began it may belong to the other container. Assert that
      //   it resolves this very instance, once there is a way to check without resolving (jastudio-rep-opus, 2026-11-16).
      //Only the winning factory enlists a participant, even when two scopes first use their transaction at once.
      var lazyUnitOfWork = _unitsOfWorkByTransaction.GetOrAdd(key, transactionKey => new Lazy<TaggregateUnitOfWork>(() =>
         new TaggregateUnitOfWork(unitOfWork, ended: () => _unitsOfWorkByTransaction.TryRemove(transactionKey, out _))));
      try { return lazyUnitOfWork.Value; }
      finally
      {
         if(!lazyUnitOfWork.IsValueCreated) _unitsOfWorkByTransaction.TryRemove(KeyValuePair.Create(key, lazyUnitOfWork));
      }
   }

   static void ThrowIfTransactionAborted(Transaction transaction)
   {
      if(transaction.TransactionInformation.Status == TransactionStatus.Aborted)
         throw new TransactionAbortedException($"The transaction of this unit of work has aborted before the unit of work ended, so the unit of work reads and changes no more taggregates, and nothing it changed will commit. A unit of work's transaction aborts like this when the unit of work outlives the transaction's timeout, of {TransactionScopeBX.DefaultTimeout.TotalSeconds} seconds unless it was given another, as a handler's registration can give it, or when something rolls the transaction back.");
   }

   static string GetTransactionKey(Transaction transaction) => transaction.TransactionInformation.LocalIdentifier;
}
