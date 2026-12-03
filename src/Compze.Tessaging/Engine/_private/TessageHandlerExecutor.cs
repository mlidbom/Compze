using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Engine.Exceptions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Engine._private;

///<summary>Executes in-process navigation and the tessage bus's handlers in their supplied scope or unit of work.
/// Tevent handlers share one transaction. Remotable navigation, including loopback, uses <see cref="Typermedia._private.TypermediaHandlerExecutor"/>
/// to distinguish a missing registration from a failure during execution or commit.</summary>
class TessageHandlerExecutor
{
   readonly TessageHandlerRoster _roster;
   readonly IScopeFactory _scopeFactory;

   internal TessageHandlerExecutor(TessageHandlerRoster roster, IScopeFactory scopeFactory)
   {
      _roster = roster;
      _scopeFactory = scopeFactory;
   }

   ///<summary>Executes every participation handler whose subscription matches <paramref name="wrappedTevent"/>, within<br/>
   /// <paramref name="unitOfWork"/> — the publisher's own unit of work for a local publish, the inbox processing's own for an<br/>
   /// exactly-once arrival.</summary>
   ///<param name="wrappedTevent">The tevent, in its publisher-identifying wrapper.</param>
   ///<param name="unitOfWork">The unit of work the handlers run in.</param>
   ///<param name="cancellationToken">The token of the execution the handlers serve, handed to each: the publisher's for a<br/>
   /// local publish, the endpoint's stopping token for an arrival the inbox handles.</param>
   public async Task ExecuteTeventHandlersAsync(IPublisherTevent<ITevent> wrappedTevent, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken)
   {
      foreach(var handler in _roster.GetTeventHandlers(wrappedTevent.GetType()))
         await handler(wrappedTevent, unitOfWork, cancellationToken).caf();
   }

   ///<summary>Executes the roster's full tevent response — see <see cref="ExecuteTeventHandlersAsync"/> — as its own unit of work:<br/>
   /// the best-effort arrival form, where no caller context exists to join.</summary>
   public async Task ExecuteTeventHandlersInOwnUnitOfWorkAsync(IPublisherTevent<ITevent> wrappedTevent, CancellationToken cancellationToken) =>
      await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await ExecuteTeventHandlersAsync(wrappedTevent, unitOfWork, cancellationToken).caf()).caf();

   ///<summary>Executes the single handler for <paramref name="tommand"/> — a tommand whose type declares no result — within<br/>
   /// <paramref name="unitOfWork"/>: the caller's session for a strictly-local send, the inbox processing's own unit of work for<br/>
   /// an exactly-once arrival.</summary>
   ///<param name="tommand">The tommand.</param>
   ///<param name="unitOfWork">The unit of work the handler runs in.</param>
   ///<param name="cancellationToken">The token of the execution the handler serves, handed to it: the sender's for an inline<br/>
   /// send, the endpoint's stopping token for an arrival the inbox handles.</param>
   public Task ExecuteTommandHandlerAsync(ITommand tommand, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken) =>
      _roster.GetVoidTommandHandler(tommand.GetType())(tommand, unitOfWork, cancellationToken);

   ///<summary>Executes the single handler for <paramref name="tommand"/>, whose result answers the caller, within <paramref name="unitOfWork"/>.</summary>
   ///<param name="tommand">The tommand.</param>
   ///<param name="unitOfWork">The unit of work the handler runs in.</param>
   ///<param name="cancellationToken">The token of the navigating caller, handed to the handler.</param>
   public async Task<TResult> ExecuteTommandHandlerAsync<TResult>(ITommand<TResult> tommand, IUnitOfWorkResolver unitOfWork, CancellationToken cancellationToken) where TResult : class =>
      (TResult)await _roster.GetTommandHandlerWithResult(tommand.GetType())(tommand, unitOfWork, cancellationToken).caf();

   ///<summary>Executes the single handler for <paramref name="tuery"/> within <paramref name="scope"/> — the caller's session:<br/>
   /// a tuery changes nothing, so its execution needs a scope, not a unit of work, and reads join whatever consistency the<br/>
   /// caller's context has.</summary>
   ///<param name="tuery">The tuery.</param>
   ///<param name="scope">The scope the handler resolves from.</param>
   ///<param name="cancellationToken">The token of the navigating caller, handed to the handler.</param>
   public async Task<TResult> ExecuteTueryHandlerAsync<TResult>(ITuery<TResult> tuery, IScopeResolver scope, CancellationToken cancellationToken) where TResult : class =>
      (TResult)await _roster.GetTueryHandler(tuery.GetType())(tuery, scope, cancellationToken).caf();
}
