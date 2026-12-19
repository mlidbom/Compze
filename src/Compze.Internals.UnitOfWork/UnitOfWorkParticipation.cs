using System.Transactions;
using Compze.DependencyInjection.Abstractions;
using Compze.UnitOfWork;
using Compze.UnitOfWork._internal;

namespace Compze.Internals.UnitOfWork;

///<summary>How Compze's frameworks take part in units of work that they didn't begin: they find the unit of work that began a<br/>
/// transaction, treat a caller's scope as a unit of work, and report a failure to the runner of a unit of work after its commit.</summary>
///<remarks>A consumer runs its work through <see cref="IScopeFactoryUnitOfWorkRunner"/> and is handed its <see cref="IUnitOfWorkResolver"/>,<br/>
/// and never needs these: they are for code that a unit of work reaches without being handed it, such as a taggregate store or<br/>
/// a tevent publisher resolved from the unit of work's scope.</remarks>
public static class UnitOfWorkParticipation
{
   //review-naming: UnitOfWorkParticipation, and its members InTheAmbientTransaction, ThatBegan, OfTheAmbientTransaction and
   //   TryReportAfterCommit, chosen by Claude, 2026-12-19.

   extension(IUnitOfWorkResolver)
   {
      ///<summary>The unit of work of <paramref name="scopeResolver"/>'s scope paired with the ambient transaction: for code that does its<br/>
      /// work in the caller's unit of work, through the scope it was resolved from.</summary>
      ///<exception cref="InvalidOperationException">There is no ambient transaction, so there is no unit of work.</exception>
      ///<remarks>The ambient transaction may be one that the caller began itself, rather than a runner: the unit of work's<br/>
      /// <see cref="IUnitOfWorkResolver.OnCommittedSuccessfully"/> and <see cref="IUnitOfWorkResolver.OnCompleted"/> then run when<br/>
      /// that transaction completes.</remarks>
      public static IUnitOfWorkResolver InTheAmbientTransaction(IScopeResolver scopeResolver) => UnitOfWorkResolver.From(scopeResolver);

      ///<summary>The unit of work whose runner, <see cref="IScopeFactoryUnitOfWorkRunner"/>, began <paramref name="transaction"/>, with the<br/>
      /// scope it began with it: null for a transaction that no runner began, such as a caller's own.</summary>
      ///<remarks>It is found for as long as the unit of work runs, also after its transaction has aborted, as when the unit of work<br/>
      /// outlives the transaction's timeout.</remarks>
      public static IUnitOfWorkResolver? ThatBegan(Transaction transaction) => AmbientUnitOfWork.Of(transaction);
   }

   extension(UnitOfWorkId)
   {
      ///<summary>The identity of the unit of work of the ambient transaction: null when there is no ambient transaction.</summary>
      public static UnitOfWorkId? OfTheAmbientTransaction() => Transaction.Current is {} ambientTransaction ? new UnitOfWorkId(ambientTransaction) : null;
   }

   extension(UnitOfWorkId @this)
   {
      ///<summary>Has the runner of this unit of work throw <paramref name="failure"/> once its committed transaction has finished<br/>
      /// notifying everything that takes part in it. False when no runner began the transaction, as when it is a caller's own.</summary>
      ///<remarks>Only for a handler of the successful commit's <see cref="Transaction.TransactionCompleted"/>. The handlers run one at a<br/>
      /// time, and throwing from one would skip the rest, the release of database connections among them.</remarks>
      public bool TryReportAfterCommit(Exception failure) => AmbientUnitOfWork.TryReportAfterCommit(@this, failure);
   }
}
