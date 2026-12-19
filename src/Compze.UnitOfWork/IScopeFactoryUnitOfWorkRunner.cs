using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.UnitOfWork._private;
using JetBrains.Annotations;

namespace Compze.UnitOfWork;

///<summary>Runs work as a unit of work, in a fresh scope of an <see cref="IScopeFactory"/>.</summary>
// ReSharper disable once InconsistentNaming extension classes are named {TypeName}CE after the type they extend; here that type is the interface IScopeFactory
public static class IScopeFactoryUnitOfWorkRunner
{
   extension(IScopeFactory @this)
   {
      ///<summary>Runs <paramref name="function"/> as its own unit of work: one fresh <see cref="IScope"/> paired with one<br/>
      /// transaction, begun and completed together, so the work either commits as a whole or rolls back as a whole.<br/>
      /// An ambient transaction, when the caller has one, is joined rather than replaced.</summary>
      ///<remarks>An ambient transaction it joins is at <see cref="IsolationLevel.ReadCommitted"/>, the isolation level of a unit of work's own,<br/>
      /// or it throws an <see cref="InvalidOperationException"/> naming both levels. A <see cref="TransactionScope"/> of the caller's own<br/>
      /// begins a transaction at <see cref="IsolationLevel.Serializable"/> unless its <see cref="TransactionOptions"/> say otherwise.</remarks>
      ///<remarks>Use <see cref="ExecuteUnitOfWorkAsync{TResult}"/> if the scope can own an async-only component. Otherwise<br/>
      /// the runner refuses before commit and the transaction rolls back. If the work fails, its exception takes precedence.<br/>
      /// A completion callback that first requests an async-only component fails at resolution. It cannot undo a commit.</remarks>
      ///<remarks>On Linux, a synchronous call to a server database, such as PostgreSQL or MySQL, waits for a free thread-pool thread to<br/>
      /// receive its answer. So synchronous units of work on pool threads that block, waiting for one another, can stall one another's<br/>
      /// database calls for seconds, on Linux only. There, run such work with <see cref="ExecuteUnitOfWorkAsync{TResult}"/>.</remarks>
      public TResult ExecuteUnitOfWork<TResult>([InstantHandle]Func<IUnitOfWorkResolver, TResult> function) =>
         @this.ExecuteInIsolatedScope(scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            return TransactionScopeBX.Execute(() =>
            {
               var result = function(run.UnitOfWorkInItsTransaction());
               scopeResolver.SealForSynchronousDisposal(nameof(ExecuteUnitOfWorkAsync));
               return result;
            });
         });

      ///<summary>Runs <paramref name="action"/> as its own unit of work — see <see cref="ExecuteUnitOfWork{TResult}"/>.</summary>
      public void ExecuteUnitOfWork([InstantHandle]Action<IUnitOfWorkResolver> action) =>
         @this.ExecuteUnitOfWork(action.ToFunc());

      ///<summary>Runs <paramref name="function"/> as its own unit of work — the async form of <see cref="ExecuteUnitOfWork{TResult}"/>:<br/>
      /// the ambient transaction flows across the function's awaits, so the whole async execution commits or rolls back as one.</summary>
      public Task<TResult> ExecuteUnitOfWorkAsync<TResult>([InstantHandle]Func<IUnitOfWorkResolver, Task<TResult>> function) =>
         @this.ExecuteInIsolatedScopeAsync(async scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            return await TransactionScopeBX.ExecuteAsync(async () => await function(run.UnitOfWorkInItsTransaction()).caf()).caf();
         });

      ///<summary>Runs <paramref name="action"/> as its own unit of work — see <see cref="ExecuteUnitOfWorkAsync{TResult}"/>.</summary>
      public Task ExecuteUnitOfWorkAsync([InstantHandle]Func<IUnitOfWorkResolver, Task> action) =>
         @this.ExecuteInIsolatedScopeAsync(async scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            await TransactionScopeBX.ExecuteAsync(async () => await action(run.UnitOfWorkInItsTransaction()).caf()).caf();
         });

      ///<summary>Runs <paramref name="action"/> as its own unit of work, whose transaction times out after<br/>
      /// <paramref name="transactionTimeout"/> instead of <see cref="TransactionScopeBX.DefaultTimeout"/>: for Compze.Tessaging's inbox,<br/>
      /// which handles a tessage in the transaction timeout its handler's registration chose.</summary>
      internal Task ExecuteUnitOfWorkAsync([InstantHandle]Func<IUnitOfWorkResolver, Task> action, TimeSpan transactionTimeout) =>
         @this.ExecuteInIsolatedScopeAsync(async scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            await TransactionScopeBX.ExecuteAsync(async () => await action(run.UnitOfWorkInItsTransaction()).caf(), transactionTimeout).caf();
         });
   }
}
