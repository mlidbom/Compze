using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;

namespace Compze.Tessaging.Typermedia;

///<summary>The minimal registrar for Typermedia tommand handlers that run in a unit of work — what an endpoint-declaration's<br/>
/// <c>RegisterTypermediaTommandHandlers</c> override receives: <see cref="IAtMostOnceTypermediaTommand"/>s and strictly-local<br/>
/// tommands, with and without a declared result. The one tommand kind that is sent rather than navigated — the exactly-once<br/>
/// tommand — explodes here at registration, pointing at <c>RegisterExactlyOnceTommandHandlers</c>, and so does an<br/>
/// <see cref="INonTransactionalTypermediaTommand"/>, whose handler <see cref="INonTransactionalTypermediaTommandHandlerRegistrar"/><br/>
/// registers.</summary>
///<remarks>A handler that takes a <see cref="CancellationToken"/> receives the token of the call it serves. For a strictly-local<br/>
/// tommand that is the navigating caller's token, given to <see cref="ILocalTypermediaNavigatorSession"/> or<br/>
/// <see cref="IIndependentLocalTypermediaNavigator"/>. For a remotable one it is the remote call's token, which<br/>
/// <see cref="IRemoteTypermediaCall"/> also gives: cancelled at the call's deadline, when its caller cancels or disconnects,<br/>
/// or when the endpoint is forced to stop.</remarks>
public interface ITypermediaTommandHandlerRegistrar
{
   ///<summary>Registers the handler for <typeparamref name="TTommand"/> — a navigated tommand whose type declares no result.<br/>
   /// The handler receives the <see cref="IUnitOfWorkResolver"/> of the unit of work its execution IS — a tommand mutates<br/>
   /// state, so its effects commit or roll back as a whole — and the token of the call it serves.</summary>
   ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler) where TTommand : ITommand;

   ///<summary>The form of <see cref="ForTommand{TTommand}(Func{TTommand,IUnitOfWorkResolver,CancellationToken,Task})"/> for a<br/>
   /// handler that waits on nothing it could give up.</summary>
   ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, Task> handler) where TTommand : ITommand
      => ForTommand<TTommand>((tommand, unitOfWork, _) => handler(tommand, unitOfWork));

   ///<summary>Registers a synchronous tommand handler that resolves its dependencies from the tommand's unit of work. A synchronous<br/>
   /// call, such as <see cref="ILocalTypermediaNavigatorSession.Execute(IStrictlyLocalTommand,CancellationToken)"/>, runs only a<br/>
   /// handler registered in a synchronous form.</summary>
   ITypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler) where TTommand : ITommand;

   ///<summary>Registers the handler for <typeparamref name="TTommand"/>, whose result is returned to the caller. The handler receives<br/>
   /// the tommand's unit of work and the token of the call it serves.</summary>
   ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task<TResult>> handler) where TTommand : ITommand<TResult> where TResult : class;

   ///<summary>The form of <see cref="ForTommand{TTommand,TResult}(Func{TTommand,IUnitOfWorkResolver,CancellationToken,Task{TResult}})"/><br/>
   /// for a handler that waits on nothing it could give up.</summary>
   ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, Task<TResult>> handler) where TTommand : ITommand<TResult> where TResult : class
      => ForTommand<TTommand, TResult>((tommand, unitOfWork, _) => handler(tommand, unitOfWork));

   ///<summary>Registers a synchronous handler whose tommand declares a result and whose dependencies come from its unit of work. A<br/>
   /// synchronous call runs only a handler registered in a synchronous form.</summary>
   ITypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IUnitOfWorkResolver, TResult> handler) where TTommand : ITommand<TResult> where TResult : class;

   ///<summary>Registers <paramref name="handler"/>, as every form that takes the handler's dependencies as parameters does:<br/>
   /// <see cref="ITypermediaTommandHandlerRegistrarMI"/>.</summary>
   internal ITypermediaTommandHandlerRegistrar Register<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler) where TTommand : ITommand;

   ///<summary>As <see cref="Register{TTommand}"/>, for a handler that returns a result.</summary>
   internal ITypermediaTommandHandlerRegistrar Register<TTommand, TResult>(TessageHandlerWithResult<TTommand, IUnitOfWorkResolver, TResult> handler) where TTommand : ITommand<TResult> where TResult : class;
}
