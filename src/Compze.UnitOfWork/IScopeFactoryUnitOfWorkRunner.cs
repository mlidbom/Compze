using System.Transactions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Internals.TransactionsBX;
using Compze.UnitOfWork._private;
using JetBrains.Annotations;

namespace Compze.UnitOfWork;

///<summary>Runs each unit of work in a fresh scope of an <see cref="IScopeFactory"/> with its own transaction.<br/>
/// Start it outside any transaction. To do more work in the same unit of work, pass on its <see cref="IUnitOfWorkResolver"/>.</summary>
// ReSharper disable once InconsistentNaming extension classes are named {TypeName}CE after the type they extend; here that type is the interface IScopeFactory
public static class IScopeFactoryUnitOfWorkRunner
{
   extension(IScopeFactory @this)
   {
      ///<summary>Runs <paramref name="function"/> in a fresh <see cref="IScope"/> and commits its<br/>
      /// <see cref="IsolationLevel.ReadCommitted"/> transaction before returning. If the work fails, it rolls back.</summary>
      ///<exception cref="InvalidOperationException">There is an ambient transaction. Start the unit of work outside any transaction.</exception>
      ///<remarks>The unit of work must own the commit. Otherwise the caller could still roll back after a successful return,<br/>
      /// and callbacks such as <see cref="IUnitOfWorkResolver.OnCommittedSuccessfully"/> could run after the scope had ended.</remarks>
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
               scopeResolver.RequireSynchronousDisposeMethodOfAllResolvedComponents();
               return result;
            });
         });

      ///<summary>Runs <paramref name="action"/> as its own unit of work. Start it outside any transaction.<br/>
      /// See <see cref="ExecuteUnitOfWork{TResult}"/>.</summary>
      public void ExecuteUnitOfWork([InstantHandle]Action<IUnitOfWorkResolver> action) =>
         @this.ExecuteUnitOfWork(action.ToFunc());

      ///<summary>Runs <paramref name="function"/> as in <see cref="ExecuteUnitOfWork{TResult}"/>. The unit of work's own transaction<br/>
      /// flows across awaits and commits before the task completes successfully.</summary>
      ///<exception cref="InvalidOperationException">There is an ambient transaction. Start the unit of work outside any transaction.</exception>
      public Task<TResult> ExecuteUnitOfWorkAsync<TResult>([InstantHandle]Func<IUnitOfWorkResolver, Task<TResult>> function) =>
         @this.ExecuteInIsolatedScopeAsync(async scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            return await TransactionScopeBX.ExecuteAsync(async () => await function(run.UnitOfWorkInItsTransaction()).caf()).caf();
         });

      ///<summary>Runs <paramref name="action"/> as its own unit of work. Start it outside any transaction.<br/>
      /// See <see cref="ExecuteUnitOfWorkAsync{TResult}"/>.</summary>
      public Task ExecuteUnitOfWorkAsync([InstantHandle]Func<IUnitOfWorkResolver, Task> action) =>
         @this.ExecuteInIsolatedScopeAsync(async scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            await TransactionScopeBX.ExecuteAsync(async () => await action(run.UnitOfWorkInItsTransaction()).caf()).caf();
         });

      ///<summary>Runs <paramref name="action"/> as in <see cref="ExecuteUnitOfWorkAsync(IScopeFactory,Func{IUnitOfWorkResolver,Task})"/>,<br/>
      /// with a transaction that rolls back once <paramref name="transactionTimeout"/> has passed, instead of<br/>
      /// <see cref="TransactionScopeBX.DefaultTimeout"/>: for work that runs longer by design, or must end sooner.</summary>
      ///<exception cref="InvalidOperationException">There is an ambient transaction. Start the unit of work outside any transaction.</exception>
      ///<remarks><see cref="TransactionManager.MaximumTimeout"/> shortens a longer timeout without saying so.</remarks>
      public Task ExecuteUnitOfWorkAsync([InstantHandle]Func<IUnitOfWorkResolver, Task> action, TimeSpan transactionTimeout) =>
         @this.ExecuteInIsolatedScopeAsync(async scopeResolver =>
         {
            using var run = new RunOfAUnitOfWork(scopeResolver);
            await TransactionScopeBX.ExecuteAsync(async () => await action(run.UnitOfWorkInItsTransaction()).caf(), transactionTimeout).caf();
         });
   }
}
