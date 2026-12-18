using System.Transactions;
using Compze.DependencyInjection._private;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.TransactionsBX;
using JetBrains.Annotations;

namespace Compze.DependencyInjection;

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
      /// the scope cannot be disposed and the runner throws after commit. If the work fails, its exception takes precedence.</remarks>
      ///<remarks>On Linux, a synchronous call to a server database, such as PostgreSQL or MySQL, waits for a free thread-pool thread to<br/>
      /// receive its answer. So synchronous units of work on pool threads that block, waiting for one another, can stall one another's<br/>
      /// database calls for seconds, on Linux only. There, run such work with <see cref="ExecuteUnitOfWorkAsync{TResult}"/>.</remarks>
      public TResult ExecuteUnitOfWork<TResult>([InstantHandle]Func<IUnitOfWorkResolver, TResult> function)
      {
         return RunSynchronously(@this, nameof(ExecuteUnitOfWorkAsync), resolver =>
         {
            using var run = new RunOfAUnitOfWork(resolver);
            return TransactionScopeBX.Execute(() => function(run.UnitOfWorkInItsTransaction()));
         });
      }

      ///<summary>Runs <paramref name="action"/> as its own unit of work — see <see cref="ExecuteUnitOfWork{TResult}"/>.</summary>
      public void ExecuteUnitOfWork([InstantHandle]Action<IUnitOfWorkResolver> action) =>
         @this.ExecuteUnitOfWork(action.ToFunc());

      ///<summary>Runs <paramref name="function"/> as its own unit of work — the async form of <see cref="ExecuteUnitOfWork{TResult}"/>:<br/>
      /// the ambient transaction flows across the function's awaits, so the whole async execution commits or rolls back as one.</summary>
      public async Task<TResult> ExecuteUnitOfWorkAsync<TResult>([InstantHandle]Func<IUnitOfWorkResolver, Task<TResult>> function)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         using var run = new RunOfAUnitOfWork(scope.Resolver);
         return await TransactionScopeBX.ExecuteAsync(async () => await function(run.UnitOfWorkInItsTransaction()).caf()).caf();
      }

      ///<summary>Runs <paramref name="action"/> as its own unit of work — see <see cref="ExecuteUnitOfWorkAsync{TResult}"/>.</summary>
      public async Task ExecuteUnitOfWorkAsync([InstantHandle]Func<IUnitOfWorkResolver, Task> action)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         using var run = new RunOfAUnitOfWork(scope.Resolver);
         await TransactionScopeBX.ExecuteAsync(async () => await action(run.UnitOfWorkInItsTransaction()).caf()).caf();
      }

      ///<summary>Runs <paramref name="action"/> as its own unit of work, whose transaction times out after<br/>
      /// <paramref name="transactionTimeout"/> instead of <see cref="TransactionScopeBX.DefaultTimeout"/>: for Compze.Tessaging's inbox,<br/>
      /// which handles a tessage in the transaction timeout its handler's registration chose.</summary>
      internal async Task ExecuteUnitOfWorkAsync([InstantHandle]Func<IUnitOfWorkResolver, Task> action, TimeSpan transactionTimeout)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         using var run = new RunOfAUnitOfWork(scope.Resolver);
         await TransactionScopeBX.ExecuteAsync(async () => await action(run.UnitOfWorkInItsTransaction()).caf(), transactionTimeout).caf();
      }

      ///<summary>Runs <paramref name="function"/> in a fresh <see cref="IScope"/> with no transaction of its own — the async<br/>
      /// form of <see cref="ExecuteInIsolatedScope{TResult}"/>: an ambient transaction, when the caller has one, flows across<br/>
      /// the function's awaits and is left as it is.</summary>
      public async Task<TResult> ExecuteInIsolatedScopeAsync<TResult>([InstantHandle]Func<IScopeResolver, Task<TResult>> function)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         return await function(scope.Resolver).caf();
      }

      ///<summary>Runs <paramref name="action"/> in a fresh <see cref="IScope"/> with no transaction of its own — see <see cref="ExecuteInIsolatedScopeAsync{TResult}"/>.</summary>
      public async Task ExecuteInIsolatedScopeAsync([InstantHandle]Func<IScopeResolver, Task> action)
      {
         var scope = @this.BeginScope();
         await using var _ = scope.caf();
         await action(scope.Resolver).caf();
      }

      ///<summary>Runs <paramref name="function"/> in a fresh <see cref="IScope"/> with no transaction of its own — the context<br/>
      /// for work that changes nothing, such as executing a tuery. This is deliberately not a unit of work: there is nothing to<br/>
      /// commit or roll back. An ambient transaction, when the caller has one, is left as it is, so reads join its consistency.</summary>
      ///<remarks>Use <see cref="ExecuteInIsolatedScopeAsync{TResult}"/> if the scope can own an async-only component. Otherwise<br/>
      /// the scope cannot be disposed and the runner throws after the work returns. A failure of the work takes precedence.</remarks>
      public TResult ExecuteInIsolatedScope<TResult>([InstantHandle]Func<IScopeResolver, TResult> function) =>
         RunSynchronously(@this, nameof(ExecuteInIsolatedScopeAsync), function);

      ///<summary>Runs <paramref name="action"/> in a fresh <see cref="IScope"/> with no transaction of its own — see <see cref="ExecuteInIsolatedScope{TResult}"/>.</summary>
      public void ExecuteInIsolatedScope([InstantHandle]Action<IScopeResolver> action) =>
         @this.ExecuteInIsolatedScope(action.ToFunc());
   }

   static TResult RunSynchronously<TResult>(IScopeFactory factory, string asynchronousRunner, Func<IScopeResolver, TResult> work)
   {
      var scope = factory.BeginScope();
      TResult result;
      Type? asyncOnlyComponent;
      try { result = work(scope.Resolver); }
      finally
      {
         asyncOnlyComponent = (scope as IScopeOfASynchronousRun)?.ComponentRequiringAsyncDisposal;
         if(asyncOnlyComponent == null) scope.Dispose();
      }

      //Only after success, so refusal cannot mask a work or commit failure.
      if(asyncOnlyComponent != null)
         throw new InvalidOperationException($"Component '{asyncOnlyComponent.FullName}' requires {nameof(IAsyncDisposable.DisposeAsync)}. The work completed but its scope could not be disposed. Use {asynchronousRunner} for work that resolves this component.");
      return result;
   }
}
