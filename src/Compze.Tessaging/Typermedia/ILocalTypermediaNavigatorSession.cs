
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>Navigates the strictly-local typermedia this endpoint itself serves within the caller's session: the<br/>
/// navigator lives in the caller's scope, and handlers execute synchronously, resolving their dependencies from that scope.<br/>
/// A tuery needs only the scope; a tommand executes within the caller's unit of work — its ambient transaction, whose<br/>
/// presence is asserted, decides the handler's effects' fate. Code outside any scope navigates through<br/>
/// <see cref="IIndependentLocalTypermediaNavigator"/>, the independent counterpart. The remotable sibling,<br/>
/// <see cref="IRemotableTypermediaNavigator"/>, browses remotable APIs, other endpoints' and this endpoint's own.</summary>
///<remarks>Each call takes the caller's cancellation token and passes it to the handler, which can give up when it is cancelled<br/>
/// (see <see cref="ITypermediaTommandHandlerRegistrar"/> and <see cref="ITueryHandlerRegistrar"/>). A token already cancelled<br/>
/// runs no handler, and the call throws <see cref="OperationCanceledException"/>. What a handler did commits or rolls back<br/>
/// with the caller's unit of work, which is the caller's to end.</remarks>
///<remarks>The synchronous <c>Execute</c> runs only a handler registered in its synchronous form, on the calling thread. Meeting one<br/>
/// registered in its asynchronous form, it throws an <see cref="InvalidOperationException"/> before the handler runs: waiting for an<br/>
/// asynchronous handler needs a free thread-pool thread, and stalls while the pool is busy. <c>ExecuteAsync</c> runs either form.</remarks>
public interface ILocalTypermediaNavigatorSession
{
   ///<summary>Synchronously executes the local handler for <paramref name="tuery"/> in the caller's scope. A tuery demands no<br/>
   /// transaction — it changes nothing — but inside the caller's transaction its reads join that transaction's consistency,<br/>
   /// so results are consistent with the caller's own writes.</summary>
   TResult Execute<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class;

   ///<summary>Synchronously executes the local handler for <paramref name="tommand"/> within the caller's unit of work: the<br/>
   /// handler's effects commit or roll back with the caller's ambient transaction, whose presence is asserted —<br/>
   /// an <see cref="IStrictlyLocalTommand"/> must be sent transactionally.</summary>
   TResult Execute<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class;

   ///<summary>Synchronously executes the local handler for <paramref name="tommand"/> within the caller's unit of work — see<br/>
   /// <see cref="Execute{TResult}(IStrictlyLocalTommand{TResult},CancellationToken)"/>.</summary>
   void Execute(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default);

   ///<summary>Executes the local handler for <paramref name="tuery"/> in the caller's scope, as<br/>
   /// <see cref="Execute{TTuery,TResult}"/> does, blocking no thread while the handler awaits.</summary>
   ///<remarks>What the handler does synchronously runs on the calling thread, as it would through <see cref="Execute{TTuery,TResult}"/>:<br/>
   /// getting a taggregate from a taggregate store, for one, is synchronous.</remarks>
   Task<TResult> ExecuteAsync<TTuery, TResult>(IStrictlyLocalTuery<TTuery, TResult> tuery, CancellationToken cancellationToken = default) where TTuery : IStrictlyLocalTuery<TTuery, TResult> where TResult : class;

   ///<summary>Executes the local handler for <paramref name="tommand"/> within the caller's unit of work, as<br/>
   /// <see cref="Execute{TResult}(IStrictlyLocalTommand{TResult},CancellationToken)"/> does, blocking no thread while the handler awaits. The<br/>
   /// caller's ambient transaction flows across the handler's awaits.</summary>
   ///<remarks>What the handler does synchronously runs on the calling thread: see <see cref="ExecuteAsync{TTuery,TResult}"/>.</remarks>
   Task<TResult> ExecuteAsync<TResult>(IStrictlyLocalTommand<TResult> tommand, CancellationToken cancellationToken = default) where TResult : class;

   ///<summary>Executes the local handler for <paramref name="tommand"/> within the caller's unit of work — see<br/>
   /// <see cref="ExecuteAsync{TResult}(IStrictlyLocalTommand{TResult},CancellationToken)"/>.</summary>
   Task ExecuteAsync(IStrictlyLocalTommand tommand, CancellationToken cancellationToken = default);
}
