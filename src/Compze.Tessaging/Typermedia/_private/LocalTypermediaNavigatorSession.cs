using Compze.Tessaging.Validation._internal;
using Compze.Internals.SystemBX.UsageGuards;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageTypes;
using Compze.Internals.UnitOfWork;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Typermedia._private;

class LocalTypermediaNavigatorSession : ILocalTypermediaNavigatorSession
{
   readonly TessageHandlerExecutor _executor;
   readonly IScopeResolver _scopeResolver;
   readonly IUsageGuard _contextGuard;

   internal LocalTypermediaNavigatorSession(TessageHandlerExecutor executor, IScopeResolver scopeResolver)
   {
      _executor = executor;
      _scopeResolver = scopeResolver;
      _contextGuard = new CombinationUsageGuard(new SingleTransactionUsageGuard(this));
   }

   public TResult Execute<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class
   {
      AssertValidToExecuteAndNotCancelled(tommand, cancellationToken);
      //CommonAssertion has asserted the caller's ambient transaction (an IStrictlyLocalTommand must be sent transactionally), so the caller's scope IS a unit of work - From certifies exactly that.
      return _executor.ExecuteTommandHandler(tommand, IUnitOfWorkResolver.InTheAmbientTransaction(_scopeResolver), SynchronousCall.Execute);
   }

   public void Execute(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default)
   {
      AssertValidToExecuteAndNotCancelled(tommand, cancellationToken);
      _executor.ExecuteTommandHandler(tommand, IUnitOfWorkResolver.InTheAmbientTransaction(_scopeResolver), SynchronousCall.Execute);
   }

   public TResult Execute<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class
   {
      AssertValidToExecuteAndNotCancelled(tuery, cancellationToken);

      // ReSharper disable once SuspiciousTypeConversion.Global
      //Todo: Test and stop disabling ReSharper warning
      if(tuery is ICreateMyOwnResultTuery<TResult> selfCreating)
         return TessageValidator.RequireResult(selfCreating, selfCreating.CreateResult());

      return _executor.ExecuteTueryHandler(tuery, _scopeResolver, SynchronousCall.Execute);
   }

   public async Task<TResult> ExecuteAsync<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class
   {
      AssertValidToExecuteAndNotCancelled(tommand, cancellationToken);
      return await _executor.ExecuteTommandHandlerAsync(tommand, IUnitOfWorkResolver.InTheAmbientTransaction(_scopeResolver), cancellationToken).caf();
   }

   public async Task ExecuteAsync(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default)
   {
      AssertValidToExecuteAndNotCancelled(tommand, cancellationToken);
      await _executor.ExecuteTommandHandlerAsync(tommand, IUnitOfWorkResolver.InTheAmbientTransaction(_scopeResolver), cancellationToken).caf();
   }

   public async Task<TResult> ExecuteAsync<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class
   {
      AssertValidToExecuteAndNotCancelled(tuery, cancellationToken);

      // ReSharper disable once SuspiciousTypeConversion.Global
      //Todo: Test and stop disabling ReSharper warning
      if(tuery is ICreateMyOwnResultTuery<TResult> selfCreating)
         return TessageValidator.RequireResult(selfCreating, selfCreating.CreateResult());

      return await _executor.ExecuteTueryHandlerAsync(tuery, _scopeResolver, cancellationToken).caf();
   }

   ///<summary>Asserts the call is valid, and runs no handler for a caller whose <paramref name="cancellationToken"/> is already cancelled.</summary>
   void AssertValidToExecuteAndNotCancelled(ITessage tessage, CancellationToken cancellationToken)
   {
      _contextGuard.EnsureAccessValid();
      TessageValidator.AssertValidToExecuteLocally(tessage);
      cancellationToken.ThrowIfCancellationRequested();
   }
}
