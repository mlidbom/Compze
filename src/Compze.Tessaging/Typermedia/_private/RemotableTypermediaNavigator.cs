using Compze.Contracts;
using Compze.Tessaging.Validation._internal;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Tessaging.Typermedia._private;

static class RemotableTypermediaNavigatorRegistrar
{
   public static IComponentRegistrar RemotableTypermediaNavigator(this IComponentRegistrar registrar)
      => registrar.Register(_private.RemotableTypermediaNavigator.RegisterWith);
}

//Todo: Build a pipeline to handle things like tommand validation, caching layers etc. Don't explicitly check for rules and optimization here with duplication across the class.
[UsedImplicitly] class RemotableTypermediaNavigator(ITypermediaRouting typermediaRouting) : IRemotableTypermediaNavigator
{
   //Singleton, deliberately: remote navigation has no unit-of-work relationship to be scoped to - a typermedia tessage cannot be sent remotely from within a transaction, and routing is a singleton - so there is nothing a scope would give it.
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IRemotableTypermediaNavigator>()
                                     .CreatedBy((ITypermediaRouting typermediaRouting) => new RemotableTypermediaNavigator(typermediaRouting)));

   readonly ITypermediaRouting _typermediaRouting = typermediaRouting;

   public void Post(IAtMostOnceTypermediaTommand tommand)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through WaitUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      PostAsync(tommand).WaitUnwrappingException();
   }

   public Task PostAsync(IAtMostOnceTypermediaTommand tommand)
   {
      AssertValidToSendRemote(tommand);
      return _typermediaRouting.PostAsync(tommand);
   }

   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through ResultUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      return PostAsync(typermediaTommand).ResultUnwrappingException();
   }

   public Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> typermediaTommand)
   {
      AssertValidToSendRemote(typermediaTommand);
      return _typermediaRouting.PostAsync(typermediaTommand);
   }

   public async Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery)
   {
      AssertValidToSendRemote(tuery);
      if(tuery is ICreateMyOwnResultTuery<TResult> selfCreating)
         return await Task.FromResult(selfCreating.CreateResult()).caf();

      return await GetAfterFastPathOptimizationAsync(tuery).caf();
   }

   async Task<TResult> GetAfterFastPathOptimizationAsync<TResult>(IRemotableTuery<TResult> tuery) => await _typermediaRouting.GetAsync(tuery).caf();

   static void AssertValidToSendRemote(ITessage tessage)
   {
      Argument.Assert(tessage is not IAdministrationTessage,
                      () => $"{tessage.GetType().FullName} is of the administration API, which the application's {nameof(IRemotableTypermediaNavigator)} doesn't navigate: navigate it on {nameof(ITessagingAdministration)}.{nameof(ITessagingAdministration.ThisEndpoint)}.");
      TessageValidator.AssertValidToSendRemote(tessage);
   }

   TResult IRemotableTypermediaNavigator.Get<TResult>(IRemotableTuery<TResult> tuery)
   {
      //todo:urgent: a synchronous wait on asynchronous work, through ResultUnwrappingException, which VSTHRD002 can't see: it
      //   holds this thread, and stalls while the thread pool is busy. See
      //   dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md (Magnus, 2026-11-24).
      return GetAsync(tuery).ResultUnwrappingException();
   }
}
