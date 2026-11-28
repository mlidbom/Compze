using System.Runtime.CompilerServices;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Engine.Exceptions;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Engine._private;

///<summary>The one implementation of handler execution: one choreography executes the <see cref="TessageHandlerRoster"/>'s full<br/>
/// response to a tessage in one execution context. A tevent's response is every compatible handler, all within the one unit of<br/>
/// work — the tessage is the unit of handling, so its handlers commit or retry as a whole and partial handling is<br/>
/// unrepresentable; a tommand's is its single handler in a unit of work; a tuery's is its single handler in a scope. Every<br/>
/// arrival path calls this one executor — the application-facing interfaces, an endpoint's inbox, an endpoint's transport server — and therefore<br/>
/// there is exactly one policy for a missing handler: the <see cref="NoHandlerException"/> the roster's lookups raise.</summary>
///<remarks>Each kind comes in two forms mirroring the unit-of-work model's UnitOfWork/Independent axis: one executing within the<br/>
/// context the caller already has (the resolver parameter says which), and one running the response in a context of its own<br/>
/// (<c>InOwnUnitOfWork</c>/<c>InIsolatedScope</c>). Every form is async end to end — handlers are async-capable from birth,<br/>
/// and the own-context forms run the async unit-of-work envelope, whose ambient transaction flows across the handlers'<br/>
/// awaits. Tevent observation is not executed here: it is the deliberately transaction-ignoring watch surface, dispatched<br/>
/// off-thread by the engine's <see cref="TeventObservationDispatcher"/>.</remarks>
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
         await ResumingOnTheThreadPoolAsync(handler(wrappedTevent, unitOfWork, cancellationToken)).caf();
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
      ResumingOnTheThreadPoolAsync(_roster.GetVoidTommandHandler(tommand.GetType())(tommand, unitOfWork, cancellationToken));

   ///<summary>Executes the single handler for <paramref name="tommand"/>, whose result answers the caller, within <paramref name="unitOfWork"/>.</summary>
   public async Task<TResult> ExecuteTommandHandlerAsync<TResult>(ITommand<TResult> tommand, IUnitOfWorkResolver unitOfWork) =>
      (TResult)await ResumingOnTheThreadPoolAsync(_roster.GetTommandHandlerWithResult(tommand.GetType())(tommand, unitOfWork)).caf();

   ///<summary>Executes the single handler for <paramref name="tommand"/> — a tommand whose type declares no result — as its own<br/>
   /// unit of work: the remote-arrival form. The handler is resolved before the unit of work opens: a missing handler is a<br/>
   /// programming error surfacing as <see cref="NoHandlerException"/>, never work worth beginning a transaction for.</summary>
   public async Task ExecuteVoidTommandHandlerInOwnUnitOfWorkAsync(ITommand tommand, CancellationToken cancellationToken)
   {
      var handler = _roster.GetVoidTommandHandler(tommand.GetType());
      await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await ResumingOnTheThreadPoolAsync(handler(tommand, unitOfWork, cancellationToken)).caf()).caf();
   }

   ///<summary>Executes the single handler for <paramref name="tommand"/>, whose result answers the caller, as its own unit of<br/>
   /// work — see <see cref="ExecuteVoidTommandHandlerInOwnUnitOfWorkAsync"/>. Untyped because it serves the wire: the transport<br/>
   /// serializes whatever the handler returns.</summary>
   public async Task<object> ExecuteTommandHandlerWithResultInOwnUnitOfWorkAsync(ITommand tommand)
   {
      var handler = _roster.GetTommandHandlerWithResult(tommand.GetType());
      return await _scopeFactory.ExecuteUnitOfWorkAsync(async unitOfWork => await ResumingOnTheThreadPoolAsync(handler(tommand, unitOfWork)).caf()).caf();
   }

   ///<summary>Executes the single handler for <paramref name="tuery"/> within <paramref name="scope"/> — the caller's session:<br/>
   /// a tuery changes nothing, so its execution needs a scope, not a unit of work, and reads join whatever consistency the<br/>
   /// caller's context has.</summary>
   public async Task<TResult> ExecuteTueryHandlerAsync<TResult>(ITuery<TResult> tuery, IScopeResolver scope) =>
      (TResult)await ResumingOnTheThreadPoolAsync(_roster.GetTueryHandler(tuery.GetType())(tuery, scope)).caf();

   ///<summary>Executes the single handler for <paramref name="tuery"/> in a fresh transactionless scope of its own: the<br/>
   /// remote-arrival form. Untyped because it serves the wire — see <see cref="ExecuteTommandHandlerWithResultInOwnUnitOfWorkAsync"/>.</summary>
   public async Task<object> ExecuteTueryHandlerInIsolatedScopeAsync(ITuery tuery)
   {
      var handler = _roster.GetTueryHandler(tuery.GetType());
      return await _scopeFactory.ExecuteInIsolatedScopeAsync(async scope => await ResumingOnTheThreadPoolAsync(handler(tuery, scope)).caf()).caf();
   }

   ///<summary>Awaits <paramref name="handling"/>, the task a handler returned, and resumes on the thread pool, whichever thread<br/>
   /// completed the task.</summary>
   ///<remarks>An await resumes on the thread that completed the task it awaits, and a handler may complete its task on a thread of<br/>
   /// its own, such as one it ran blocking work on. What follows the handler would then run on that thread: the next handler, the<br/>
   /// commit of its unit of work, the inbox's marking the tessage handled. Such a thread may end meanwhile, and Windows cancels the<br/>
   /// I/O a thread began when it ends: a database read fails with a <see cref="System.Net.Sockets.SocketException"/> 995, and the<br/>
   /// handling rolls back and is tried again.</remarks>
   static async Task ResumingOnTheThreadPoolAsync(Task handling)
   {
      await handling.caf();
      await ResumeOnTheThreadPool();
   }

   ///<summary>As <see cref="ResumingOnTheThreadPoolAsync(Task)"/>, for a handler that returns a result.</summary>
   static async Task<TResult> ResumingOnTheThreadPoolAsync<TResult>(Task<TResult> handling)
   {
      var result = await handling.caf();
      await ResumeOnTheThreadPool();
      return result;
   }

   ///<summary>Awaited, goes on on a thread-pool thread, unless on one already: <see cref="ConfigureAwaitOptions.ForceYielding"/><br/>
   /// queues the rest of the awaiting method to the thread pool, whatever <see cref="SynchronizationContext"/> the thread has.</summary>
   ///<remarks>It moves only the method that awaits it. An async method of its own that awaited it would return its task to its<br/>
   /// caller still on this thread, and its caller would go on there whenever the thread pool had completed that task before the<br/>
   /// caller looked, as some of the specification's cases did in CI.</remarks>
   static ConfiguredTaskAwaitable ResumeOnTheThreadPool() =>
      Task.CompletedTask.ConfigureAwait(Thread.CurrentThread.IsThreadPoolThread ? ConfigureAwaitOptions.None : ConfigureAwaitOptions.ForceYielding);
}
