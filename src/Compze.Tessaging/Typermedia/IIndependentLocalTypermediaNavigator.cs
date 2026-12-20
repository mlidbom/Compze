
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>Navigates the strictly-local typermedia this endpoint itself serves from code that runs outside any unit of<br/>
/// work: application code with no ambient scope or transaction. Each tommand executes as its own independent unit of work;<br/>
/// each tuery executes in its own fresh scope with no transaction — a tuery changes nothing, so there is nothing to commit.<br/>
/// The independent counterpart of <see cref="ILocalTypermediaNavigatorSession"/>, which navigates within the caller's<br/>
/// session.</summary>
///<remarks>Independence is asserted, not assumed: navigating from within an ambient transaction throws, because the execution<br/>
/// would silently join that transaction instead of standing alone. Inside a unit of work, navigate through<br/>
/// <see cref="ILocalTypermediaNavigatorSession"/>, which deliberately joins it. Resolvable from the root: a singleton, so<br/>
/// plain application classes take it as an ordinary constructor dependency.</remarks>
///<remarks>Each call takes the caller's cancellation token and passes it to the handler, which can give up when it is cancelled<br/>
/// (see <see cref="ITypermediaTommandHandlerRegistrar"/> and <see cref="ITueryHandlerRegistrar"/>). A token already cancelled<br/>
/// runs no handler. A tommand's unit of work commits only if the token is still uncancelled once the handler has returned,<br/>
/// so a cancelled call rolls back what its handler did, even when the handler ignored the token. A cancelled call throws<br/>
/// <see cref="OperationCanceledException"/>.</remarks>
///<remarks>Once the engine's stop has begun, an endpoint's (<see cref="Endpoints.IEndpoint.StopAsync"/>) or a plain container's<br/>
/// (<see cref="Engine.ILocalTessagingEngine.StopAsync"/>), a tommand is rejected before its handler runs, with an<br/>
/// <see cref="InvalidOperationException"/> that names what stopped: nothing commits through a stopped engine. A tuery still runs.</remarks>
///<remarks>The synchronous <c>Execute</c> runs only a handler registered in its synchronous form, as<br/>
/// <see cref="ILocalTypermediaNavigatorSession"/>'s does: one registered in its asynchronous form makes it throw an<br/>
/// <see cref="InvalidOperationException"/> before the handler runs. <c>ExecuteAsync</c> runs either form.</remarks>
public interface IIndependentLocalTypermediaNavigator
{
   ///<summary>Executes the local handler for <paramref name="tuery"/> in its own fresh scope, with no transaction —<br/>
   /// see <see cref="ILocalTypermediaNavigatorSession.Execute{TTuery,TResult}"/>.</summary>
   TResult Execute<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class;

   ///<summary>Executes the local handler for <paramref name="tommand"/> as its own unit of work, committed when the call<br/>
   /// returns — see <see cref="ILocalTypermediaNavigatorSession.Execute{TResult}(IStrictlyLocalTommand{TResult},CancellationToken)"/>.</summary>
   TResult Execute<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class;

   ///<summary>Executes the local handler for <paramref name="tommand"/> as its own unit of work, committed when the call<br/>
   /// returns — see <see cref="ILocalTypermediaNavigatorSession.Execute(IStrictlyLocalTommand,CancellationToken)"/>.</summary>
   void Execute(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default);

   ///<summary>Executes the local handler for <paramref name="tuery"/> in its own fresh scope, with no transaction, as<br/>
   /// <see cref="Execute{TTuery,TResult}"/> does, blocking no thread while the handler awaits — for callers that are<br/>
   /// asynchronous themselves, such as an ASP.NET Core route.</summary>
   ///<remarks>What runs synchronously beneath still holds the thread it runs on: the handler's own synchronous work, such as getting a<br/>
   /// taggregate from a taggregate store, and, for a tommand, the commit, which <see cref="System.Transactions"/> makes synchronously.</remarks>
   Task<TResult> ExecuteAsync<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class;

   ///<summary>Executes the local handler for <paramref name="tommand"/> as its own unit of work, committed before the returned<br/>
   /// task completes, as <see cref="Execute{TResult}(IStrictlyLocalTommand{TResult},CancellationToken)"/> does, blocking no thread while the handler awaits.</summary>
   ///<remarks>What still blocks a thread: see <see cref="ExecuteAsync{TTuery,TResult}"/>.</remarks>
   Task<TResult> ExecuteAsync<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class;

   ///<summary>Executes the local handler for <paramref name="tommand"/> as its own unit of work — see<br/>
   /// <see cref="ExecuteAsync{TResult}(IStrictlyLocalTommand{TResult},CancellationToken)"/>.</summary>
   Task ExecuteAsync(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default);
}
