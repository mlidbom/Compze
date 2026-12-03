using Compze.Tessaging._private.Transport;
using Compze.Contracts;
using Compze.Tessaging.Validation._internal;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.Transport;
using JetBrains.Annotations;

namespace Compze.Tessaging.Typermedia._private;

static class RemotableTypermediaNavigatorRegistrar
{
   public static IComponentRegistrar RemotableTypermediaNavigator(this IComponentRegistrar registrar)
      => registrar.Register(_private.RemotableTypermediaNavigator.RegisterWith);
}

//Todo: Build a pipeline to handle things like tommand validation, caching layers etc. Don't explicitly check for rules and optimization here with duplication across the class.
#pragma warning disable CA1068 // The public navigator accepts the caller's token before its optional deadline.
[UsedImplicitly] class RemotableTypermediaNavigator(ITypermediaRouting typermediaRouting) : IRemotableTypermediaNavigator
{
   //Singleton, deliberately: remote navigation has no unit-of-work relationship to be scoped to - a typermedia tessage cannot be sent remotely from within a transaction, and routing is a singleton - so there is nothing a scope would give it.
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IRemotableTypermediaNavigator>()
                                     .CreatedBy((ITypermediaRouting typermediaRouting) => new RemotableTypermediaNavigator(typermediaRouting)));

   readonly ITypermediaRouting _typermediaRouting = typermediaRouting;

   //todo:urgent: the synchronous navigator wrappers wait on asynchronous work and can stall a busy thread pool.
   //   See dev_docs/TODO/synchronous-paths-that-need-a-free-thread-pool-thread.md.
   public void Post(IAtMostOnceTypermediaTommand tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) =>
      PostAsync(tommand, cancellationToken, deadline).WaitUnwrappingException();

   public Task PostAsync(IAtMostOnceTypermediaTommand tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) =>
      NavigateAsync(tommand, deadline, cancellationToken, async call =>
      {
         await _typermediaRouting.PostAsync(tommand, call).caf();
         return unit;
      });

   public TResult Post<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      PostAsync(tommand, cancellationToken, deadline).ResultUnwrappingException();

   public Task<TResult> PostAsync<TResult>(IAtMostOnceTypermediaTommand<TResult> tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      NavigateAsync(tommand, deadline, cancellationToken, call => _typermediaRouting.PostAsync(tommand, call));

   public Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      NavigateAsync(tuery, deadline, cancellationToken, call => tuery is ICreateMyOwnResultTuery<TResult> selfCreating
                                                                  ? Task.FromResult(TessageValidator.RequireResult(selfCreating, selfCreating.CreateResult()))
                                                                  : _typermediaRouting.GetAsync(tuery, call));

   static async Task<TResult> NavigateAsync<TResult>(ITypermediaTessage tessage, RemoteCallDeadline? deadline, CancellationToken caller, Func<RemoteCallLifetime, Task<TResult>> navigate)
   {
      var call = RemoteCallLifetime.OfACall(deadline ?? RemoteCallDeadline.Default, caller);
      try
      {
         AssertValidToSendRemote(tessage);
         call.Token.ThrowIfCancellationRequested();
         return await navigate(call).caf();
      }
      catch(RemoteCallCanceledException abandoned) when(abandoned.CancellationToken == call.Token && call.Token.IsCancellationRequested)
      {
         throw call.CallerAbandoned(abandoned.MayHaveExecuted);
      }
      catch(OperationCanceledException cancellation) when(cancellation.CancellationToken == call.Token && call.Token.IsCancellationRequested)
      {
         throw call.CallerAbandoned(mayHaveExecuted: false);
      }
      finally { await call.DisposeAsync().caf(); }
   }

   static void AssertValidToSendRemote(ITessage tessage)
   {
      Argument.Assert(tessage is not IAdministrationTessage,
                      () => $"{tessage.GetType().FullName} is of the administration API, which the application's {nameof(IRemotableTypermediaNavigator)} doesn't navigate: navigate it on {nameof(ITessagingAdministration)}.{nameof(ITessagingAdministration.ThisEndpoint)}.");
      TessageValidator.AssertValidToSendRemote(tessage);
   }

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      GetAsync(tuery, cancellationToken, deadline).ResultUnwrappingException();
}
