using Compze.Tessaging._private.Transport;
using Compze.Internals.Contracts;
using Compze.Tessaging.Validation._internal;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Administration._private;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;

namespace Compze.Tessaging.Typermedia._private;

static class RemotableTypermediaNavigatorRegistrar
{
   public static IComponentRegistrar RemotableTypermediaNavigator(this IComponentRegistrar registrar)
      => registrar.Register(_private.RemotableTypermediaNavigator.RegisterWith);
}

//Todo: Build a pipeline to handle things like tommand validation, caching layers etc. Don't explicitly check for rules and optimization here with duplication across the class.
#pragma warning disable CA1068 // The public navigator accepts the caller's token before its optional deadline.
[UsedImplicitly] class RemotableTypermediaNavigator(ITypermediaRouting typermediaRouting, TimeProvider clock) : IRemotableTypermediaNavigator
{
   //Singleton, deliberately: remote navigation has no unit-of-work relationship to be scoped to - a typermedia tessage cannot be sent remotely from within a transaction, and routing is a singleton - so there is nothing a scope would give it.
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<IRemotableTypermediaNavigator>()
                                     .CreatedBy((ITypermediaRouting typermediaRouting, TimeProvider clock) => new RemotableTypermediaNavigator(typermediaRouting, clock)));

   readonly ITypermediaRouting _typermediaRouting = typermediaRouting;
   readonly TimeProvider _clock = clock;
   TimeProvider IRemotableTypermediaNavigator.Clock => _clock;

   public void Post(IRemotableTypermediaTommand tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) =>
      Navigate(tommand, deadline, cancellationToken, call =>
      {
         _typermediaRouting.Post(tommand, call);
         return unit;
      });

   public Task PostAsync(IRemotableTypermediaTommand tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) =>
      NavigateAsync(tommand, deadline, cancellationToken, async call =>
      {
         await _typermediaRouting.PostAsync(tommand, call).caf();
         return unit;
      });

   public TResult Post<TResult>(IRemotableTypermediaTommand<TResult> tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      Navigate(tommand, deadline, cancellationToken, call => _typermediaRouting.Post(tommand, call));

   public Task<TResult> PostAsync<TResult>(IRemotableTypermediaTommand<TResult> tommand, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      NavigateAsync(tommand, deadline, cancellationToken, call => _typermediaRouting.PostAsync(tommand, call));

   public TResult Get<TResult>(IRemotableTuery<TResult> tuery, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      Navigate(tuery, deadline, cancellationToken, call => tuery is IResultCreatingTuery<TResult> selfCreating
                                                             ? TessageValidator.RequireResult(selfCreating, selfCreating.CreateResult())
                                                             : _typermediaRouting.Get(tuery, call));

   public Task<TResult> GetAsync<TResult>(IRemotableTuery<TResult> tuery, CancellationToken cancellationToken, RemoteCallDeadline? deadline) where TResult : class =>
      NavigateAsync(tuery, deadline, cancellationToken, call => tuery is IResultCreatingTuery<TResult> selfCreating
                                                                  ? Task.FromResult(TessageValidator.RequireResult(selfCreating, selfCreating.CreateResult()))
                                                                  : _typermediaRouting.GetAsync(tuery, call));

   ///<summary>A synchronous call, from start to finish on the calling thread: for a type another endpoint serves, every wait in<br/>
   /// it is woken without a thread-pool thread.</summary>
   TResult Navigate<TResult>(ITypermediaTessage tessage, RemoteCallDeadline? deadline, CancellationToken caller, Func<RemoteCallLifetime, TResult> navigate)
   {
      using var call = RemoteCallLifetime.CreateForCaller(RemoteCallBudget.FromDeadline(deadline, _clock), caller);
      try
      {
         AssertValidToSendRemote(tessage);
         call.Token.ThrowIfCancellationRequested();
         return navigate(call);
      }
      catch(OperationCanceledException cancellation) when(call.IsCallCancellation(cancellation))
      {
         throw call.CreateCallerException(cancellation);
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
   }

   async Task<TResult> NavigateAsync<TResult>(ITypermediaTessage tessage, RemoteCallDeadline? deadline, CancellationToken caller, Func<RemoteCallLifetime, Task<TResult>> navigate)
   {
      var call = RemoteCallLifetime.CreateForCaller(RemoteCallBudget.FromDeadline(deadline, _clock), caller);
      try
      {
         AssertValidToSendRemote(tessage);
         call.Token.ThrowIfCancellationRequested();
         return await navigate(call).caf();
      }
      catch(OperationCanceledException cancellation) when(call.IsCallCancellation(cancellation))
      {
         throw call.CreateCallerException(cancellation);
      }
      catch(PeerExchangeFailedException failure)
      {
         throw failure.CallerException;
      }
      finally { await call.DisposeAsync().caf(); }
   }

   static void AssertValidToSendRemote(ITessage tessage)
   {
      Argument.Assert(tessage is not IAdministrationTessage,
                      $"{tessage.GetType().FullName} is of the administration API, which the application's {nameof(IRemotableTypermediaNavigator)} doesn't navigate: navigate it on {nameof(ITessagingAdministration)}.{nameof(ITessagingAdministration.Navigator)}.");
      TessageValidator.AssertValidToSendRemote(tessage);
   }
}
