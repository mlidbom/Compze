using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>The minimal registrar for tuery handlers — what an endpoint-declaration's <c>RegisterTueryHandlers</c><br/>
/// override receives.</summary>
///<remarks>A handler that takes a <see cref="CancellationToken"/> receives the token of the call it serves. For a strictly-local<br/>
/// tuery that is the navigating caller's token, given to <see cref="ILocalTypermediaNavigatorSession"/> or<br/>
/// <see cref="IIndependentLocalTypermediaNavigator"/>. For a remotable one it is the remote call's token, which<br/>
/// <see cref="IRemoteTypermediaCall"/> also gives: cancelled at the call's deadline, when its caller cancels or disconnects,<br/>
/// or when the endpoint is forced to stop.</remarks>
///<remarks>A handler must only read. That of a remotable tuery can run twice for one call, the second time possibly before the first has<br/>
/// ended: another endpoint that loses its connection while it waits for the result asks once more.</remarks>
public interface ITueryHandlerRegistrar
{
   ///<summary>Registers the handler for <typeparamref name="TTuery"/>. Tuery handlers receive a plain <see cref="IScopeResolver"/>,<br/>
   /// deliberately: a tuery changes nothing, so its execution is a scope, not a unit of work. The handler also receives the<br/>
   /// token of the call it serves.</summary>
   ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTuery : ITuery<TResult> where TResult : class;

   ///<summary>The form of <see cref="ForTuery{TTuery,TResult}(Func{TTuery,IScopeResolver,CancellationToken,Task{TResult}})"/><br/>
   /// for a handler that waits on nothing it could give up.</summary>
   ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, Task<TResult>> handler) where TTuery : ITuery<TResult> where TResult : class
      => ForTuery<TTuery, TResult>((tuery, scope, _) => handler(tuery, scope));

   ///<summary>Registers a synchronous tuery handler that resolves its dependencies from the tuery's scope. A synchronous call, such<br/>
   /// as <see cref="ILocalTypermediaNavigatorSession.Execute{TTuery,TResult}"/>, runs only a handler registered in a synchronous form.</summary>
   ITueryHandlerRegistrar ForTuery<TTuery, TResult>(Func<TTuery, IScopeResolver, TResult> handler) where TTuery : ITuery<TResult> where TResult : class;

   ///<summary>Registers <paramref name="handler"/>, as every form that takes the handler's dependencies as parameters does:<br/>
   /// <see cref="ITueryHandlerRegistrarMI"/>.</summary>
   internal ITueryHandlerRegistrar Register<TTuery, TResult>(TessageHandlerWithResult<TTuery, IScopeResolver, TResult> handler) where TTuery : ITuery<TResult> where TResult : class;
}
