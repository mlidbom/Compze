using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.Tasks;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Engine._private;

///<summary>Executes in-process navigation and the tessage bus's handlers in their supplied scope or unit of work.
/// Tevent handlers share one transaction. Remotable navigation, including loopback, uses <see cref="Typermedia._private.TypermediaHandlerExecutor"/>
/// to distinguish a missing registration from a failure during execution or commit.</summary>
///<remarks>Each execution has a synchronous form, for a <see cref="SynchronousCall"/>, which runs only handlers registered in their<br/>
/// synchronous form, on the calling thread, and refuses one registered in its asynchronous form before running any; and an asynchronous<br/>
/// form, which runs either.</remarks>
class TessageHandlerExecutor
{
   readonly TessageHandlerMap _handlerMap;
   readonly IScopeFactory _scopeFactory;

   internal TessageHandlerExecutor(TessageHandlerMap handlerMap, IScopeFactory scopeFactory)
   {
      _handlerMap = handlerMap;
      _scopeFactory = scopeFactory;
   }

   ///<summary>Executes every participation handler whose subscription matches <paramref name="wrappedTevent"/>, within<br/>
   /// <paramref name="unitOfWork"/>, on the calling thread, for <paramref name="call"/>: having first asserted that every one of them was<br/>
   /// registered in its synchronous form, so that none runs when one can't. See <see cref="ExecuteTeventHandlersAsync"/>.</summary>
   public void ExecuteTeventHandlers(IPublisherTevent<ITevent> wrappedTevent, IUnitOfWorkResolver unitOfWork, SynchronousCall call)
   {
      var registrations = _handlerMap.GetMatchingTeventHandlerRegistrations(wrappedTevent.GetType());
      call.AssertItCanRunEveryOneOf(registrations, wrappedTevent.Tevent);
      foreach(var registration in registrations)
         registration.Handler.Run(wrappedTevent, unitOfWork);
   }

   ///<summary>Executes every participation handler whose subscription matches <paramref name="wrappedTevent"/>, within<br/>
   /// <paramref name="unitOfWork"/> — the publisher's own for a local publish, the inbox processing's own for an exactly-once arrival.</summary>
   ///<param name="wrappedTevent">The tevent, in its publisher-identifying wrapper.</param>
   ///<param name="unitOfWork">The unit of work the handlers run in.</param>
   ///<param name="cancellationToken">The token of the execution the handlers serve, handed to each: the publisher's for a<br/>
   /// local publish, the endpoint's stopping token for an arrival the inbox handles.</param>
   public async Task ExecuteTeventHandlersAsync(IPublisherTevent<ITevent> wrappedTevent, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken)
   {
      foreach(var registration in _handlerMap.GetMatchingTeventHandlerRegistrations(wrappedTevent.GetType()))
         await registration.Handler.RunAsync(wrappedTevent, unitOfWork, cancellationToken).caf();
   }

   ///<summary>Executes all matching tevent handlers — see <see cref="ExecuteTeventHandlersAsync"/> — as its own unit of work:<br/>
   /// the best-effort arrival form, where no caller context exists to join.</summary>
   public async Task ExecuteTeventHandlersInOwnUnitOfWorkAsync(IPublisherTevent<ITevent> wrappedTevent, CancellationToken cancellationToken) =>
      await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await ExecuteTeventHandlersAsync(wrappedTevent, unitOfWork, cancellationToken).caf()).caf();

   ///<summary>Executes the single handler for <paramref name="tommand"/> — a tommand whose type declares no result — within<br/>
   /// <paramref name="unitOfWork"/>, on the calling thread, for <paramref name="call"/>: see <see cref="ExecuteTommandHandlerAsync(ITommand,IUnitOfWorkResolver,CancellationToken)"/>.</summary>
   public void ExecuteTommandHandler(ITommand tommand, IUnitOfWorkResolver unitOfWork, SynchronousCall call)
   {
      var handler = _handlerMap.GetRegisteredVoidTommandHandler(tommand.GetType());
      call.AssertItCanRunTheHandlerOf(tommand.GetType(), handler.IsSynchronous);
      handler.Run(tommand, unitOfWork);
   }

   ///<summary>Executes the single handler for <paramref name="tommand"/> — a tommand whose type declares no result — within<br/>
   /// <paramref name="unitOfWork"/>: the caller's session for a strictly-local send, the inbox processing's own unit of work for<br/>
   /// an exactly-once arrival.</summary>
   ///<param name="tommand">The tommand.</param>
   ///<param name="unitOfWork">The unit of work the handler runs in.</param>
   ///<param name="cancellationToken">The token of the execution the handler serves, handed to it: the sender's for an inline<br/>
   /// send, the endpoint's stopping token for an arrival the inbox handles.</param>
   public Task ExecuteTommandHandlerAsync(ITommand tommand, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken) =>
      _handlerMap.GetRegisteredVoidTommandHandler(tommand.GetType()).RunAsync(tommand, unitOfWork, cancellationToken);

   ///<summary>Executes the single handler for <paramref name="tommand"/>, whose result answers the caller, within <paramref name="unitOfWork"/>,<br/>
   /// on the calling thread, for <paramref name="call"/>.</summary>
   public TResult ExecuteTommandHandler<TResult>(ITommand<TResult> tommand, IUnitOfWorkResolver unitOfWork, SynchronousCall call) where TResult : class
   {
      var handler = _handlerMap.GetRegisteredTommandHandlerWithResult(tommand.GetType());
      call.AssertItCanRunTheHandlerOf(tommand.GetType(), handler.IsSynchronous);
      return (TResult)handler.Run(tommand, unitOfWork);
   }

   ///<summary>Executes the single handler for <paramref name="tommand"/>, whose result answers the caller, within <paramref name="unitOfWork"/>.</summary>
   ///<param name="tommand">The tommand.</param>
   ///<param name="unitOfWork">The unit of work the handler runs in.</param>
   ///<param name="cancellationToken">The token of the navigating caller, handed to the handler.</param>
   public async Task<TResult> ExecuteTommandHandlerAsync<TResult>(ITommand<TResult> tommand, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken) where TResult : class =>
      (TResult)await _handlerMap.GetRegisteredTommandHandlerWithResult(tommand.GetType()).RunAsync(tommand, unitOfWork, cancellationToken).caf();

   ///<summary>Executes the single handler for <paramref name="tuery"/> within <paramref name="scope"/>, on the calling thread, for<br/>
   /// <paramref name="call"/>: see <see cref="ExecuteTueryHandlerAsync{TResult}"/>.</summary>
   public TResult ExecuteTueryHandler<TResult>(ITuery<TResult> tuery, IScopeResolver scope, SynchronousCall call) where TResult : class
   {
      var handler = _handlerMap.GetRegisteredTueryHandler(tuery.GetType());
      call.AssertItCanRunTheHandlerOf(tuery.GetType(), handler.IsSynchronous);
      return (TResult)handler.Run(tuery, scope);
   }

   ///<summary>Executes the single handler for <paramref name="tuery"/> within <paramref name="scope"/> — the caller's session:<br/>
   /// a tuery changes nothing, so its execution needs a scope, not a unit of work, and reads join whatever consistency the<br/>
   /// caller's context has.</summary>
   ///<param name="tuery">The tuery.</param>
   ///<param name="scope">The scope the handler resolves from.</param>
   ///<param name="cancellationToken">The token of the navigating caller, handed to the handler.</param>
   public async Task<TResult> ExecuteTueryHandlerAsync<TResult>(ITuery<TResult> tuery, IScopeResolver scope, CancellationToken cancellationToken) where TResult : class =>
      (TResult)await _handlerMap.GetRegisteredTueryHandler(tuery.GetType()).RunAsync(tuery, scope, cancellationToken).caf();
}
