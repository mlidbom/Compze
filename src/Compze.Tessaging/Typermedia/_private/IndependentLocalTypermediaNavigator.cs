using System.Transactions;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Typermedia._private;

static class IndependentLocalTypermediaNavigatorRegistrar
{
   public static IComponentRegistrar IndependentLocalTypermediaNavigator(this IComponentRegistrar registrar)
      => registrar.Register(_private.IndependentLocalTypermediaNavigator.RegisterWith);
}

///<summary>The <see cref="IIndependentLocalTypermediaNavigator"/>: runs each tommand as its own unit of work<br/>
/// (<c>ExecuteUnitOfWork</c>) and each tuery in its own fresh transactionless scope (<c>ExecuteInIsolatedScope</c>), delegating<br/>
/// the execution itself to the <see cref="ILocalTypermediaNavigatorSession"/> of the context it begins — after asserting<br/>
/// that the caller stands outside any ambient transaction, so an independent execution can never silently join a caller's<br/>
/// unit of work, and, for a tommand, that the engine's <see cref="AdmissionOfUnitsOfWork"/> would admit its unit of work.</summary>
[UsedImplicitly] class IndependentLocalTypermediaNavigator : IIndependentLocalTypermediaNavigator
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IIndependentLocalTypermediaNavigator>()
                                     .CreatedBy((IScopeFactory scopeFactory, AdmissionOfUnitsOfWork admission) => new IndependentLocalTypermediaNavigator(scopeFactory, admission)));

   readonly IScopeFactory _scopeFactory;
   readonly AdmissionOfUnitsOfWork _admission;

   IndependentLocalTypermediaNavigator(IScopeFactory scopeFactory, AdmissionOfUnitsOfWork admission)
   {
      _scopeFactory = scopeFactory;
      _admission = admission;
   }

   public TResult Execute<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class
   {
      AssertNoAmbientTransaction();
      return _scopeFactory.ExecuteInIsolatedScope(scope => scope.Resolve<ILocalTypermediaNavigatorSession>().Execute(tuery, cancellationToken));
   }

   public TResult Execute<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class
   {
      AssertNoAmbientTransaction();
      _admission.AssertAdmitsANewUnitOfWorkExecuting(tommand);
      return _scopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         var result = unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(tommand, cancellationToken);
         RollBackIfCancelled(cancellationToken);
         return result;
      });
   }

   public void Execute(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default)
   {
      AssertNoAmbientTransaction();
      _admission.AssertAdmitsANewUnitOfWorkExecuting(tommand);
      _scopeFactory.ExecuteUnitOfWork(unitOfWork =>
      {
         unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().Execute(tommand, cancellationToken);
         RollBackIfCancelled(cancellationToken);
      });
   }

   public async Task<TResult> ExecuteAsync<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class
   {
      AssertNoAmbientTransaction();
      return await _scopeFactory.ExecuteInIsolatedScopeAsync(async scope => await scope.Resolve<ILocalTypermediaNavigatorSession>().ExecuteAsync(tuery, cancellationToken).caf()).caf();
   }

   public async Task<TResult> ExecuteAsync<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class
   {
      AssertNoAmbientTransaction();
      _admission.AssertAdmitsANewUnitOfWorkExecuting(tommand);
      return await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         var result = await unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().ExecuteAsync(tommand, cancellationToken).caf();
         RollBackIfCancelled(cancellationToken);
         return result;
      }).caf();
   }

   public async Task ExecuteAsync(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default)
   {
      AssertNoAmbientTransaction();
      _admission.AssertAdmitsANewUnitOfWorkExecuting(tommand);
      await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork =>
      {
         await unitOfWork.Resolve<ILocalTypermediaNavigatorSession>().ExecuteAsync(tommand, cancellationToken).caf();
         RollBackIfCancelled(cancellationToken);
      }).caf();
   }

   ///<summary>Throws when the caller has cancelled <paramref name="cancellationToken"/> by the time a tommand's handler has<br/>
   /// returned, so that the unit of work this navigator was about to commit rolls back: a caller that has cancelled never has<br/>
   /// a handler's effects committed for it, even by a handler that ignored the token.</summary>
   static void RollBackIfCancelled(CancellationToken cancellationToken) => cancellationToken.ThrowIfCancellationRequested();

   static void AssertNoAmbientTransaction() =>
      State.Assert(Transaction.Current == null,
                   () => $"{nameof(IIndependentLocalTypermediaNavigator)} was called from within an ambient transaction — inside a unit of work. An independent execution runs in its own context; called here it would silently join the caller's transaction instead of standing alone. Navigate through {nameof(ILocalTypermediaNavigatorSession)}, which deliberately joins the caller's unit of work.");
}
