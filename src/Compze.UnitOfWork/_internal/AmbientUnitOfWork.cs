using System.Collections.Concurrent;
using System.Transactions;
using Compze.Contracts;
using Compze.SystemBX;
using static Compze.Contracts.Contract;

namespace Compze.UnitOfWork._internal;

///<summary>The unit of work that began each ambient transaction, found from the transaction alone: so that code deep in a unit of<br/>
/// work, such as a taggregate store reached through a reference a caller holds, works in its scope without being handed it.</summary>
///<remarks>Only a unit of work that began its transaction is kept: one that joined an ambient transaction has a scope that ends<br/>
/// before the transaction commits, so work deferred to the commit can't run in it.</remarks>
///<remarks>A unit of work is kept for as long as it runs, until after its transaction has committed or rolled back. That is longer<br/>
/// than its transaction lasts when the transaction aborts before the unit of work ends, as when the unit of work outlives the<br/>
/// transaction's timeout, so the unit of work is still found from the transaction then: what it does next can be told that its<br/>
/// transaction has aborted, and a transaction for which none is found is one that no unit of work began.</remarks>
sealed class AmbientUnitOfWork : IDisposable
{
   static readonly ConcurrentDictionary<string, AmbientUnitOfWork> UnitsOfWorkByTransaction = new();

   readonly IUnitOfWorkResolver _unitOfWork;
   FailureGatherer? _failuresAfterCommit;

   AmbientUnitOfWork(IUnitOfWorkResolver unitOfWork) => _unitOfWork = unitOfWork;

   ///<summary>The unit of work that began <paramref name="transaction"/>, or null for a caller's own transaction.</summary>
   internal static IUnitOfWorkResolver? Of(Transaction transaction) =>
      UnitsOfWorkByTransaction.GetValueOrDefault(transaction.TransactionInformation.LocalIdentifier)?._unitOfWork;

   ///<summary>Records <paramref name="unitOfWork"/> as the one that began the ambient transaction, until the registration it returns<br/>
   /// is disposed, as the unit of work's run ends.</summary>
   internal static IDisposable Began(IUnitOfWorkResolver unitOfWork)
   {
      var registration = new AmbientUnitOfWork(unitOfWork);
      var key = unitOfWork.Id.TransactionIdentifier;
      Invariant.Assert(UnitsOfWorkByTransaction.TryAdd(key, registration), $"A unit of work is already registered as the one that began the transaction {key}.");
      return registration;
   }

   ///<summary>Has the owning runner throw <paramref name="failure"/> once the transaction has finished notifying its participants.<br/>
   /// Returns false if the transaction has no owning runner.</summary>
   ///<remarks>Only for use inside a successful commit's <see cref="Transaction.TransactionCompleted"/> handlers. They run<br/>
   /// one at a time. Throwing from one would skip the others, including the release of database connections.</remarks>
   internal static bool TryReportAfterCommit(UnitOfWorkId id, Exception failure)
   {
      if(!UnitsOfWorkByTransaction.TryGetValue(id.TransactionIdentifier, out var registration)) return false;
      (registration._failuresAfterCommit ??= new FailureGatherer()).Add(failure);
      return true;
   }

   public void Dispose()
   {
      UnitsOfWorkByTransaction.TryRemove(_unitOfWork.Id.TransactionIdentifier, out _);
      _failuresAfterCommit?.ThrowIfAny("Several failures occurred after the unit of work committed.");
   }
}
