using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Typermedia;

///<summary>The minimal registrar for the handlers of <see cref="INonTransactionalTypermediaTommand"/>s: tommands whose handler runs<br/>
/// outside any transaction or unit of work, in a fresh scope, as a tuery's handler does. What an endpoint-declaration's<br/>
/// <c>RegisterNonTransactionalTypermediaTommandHandlers</c> override receives.</summary>
///<remarks>What such a handler is for: a tommand that acts outside the database, such as typing into another program, starting a<br/>
/// process or running Git, which a unit of work would hold a transaction open around, roll back after its timeout, and could run<br/>
/// again. The caller gets the handler's result when it returns, and its failure when it throws. The handler runs once for each<br/>
/// post, and is never run again. A handler that must record something before it acts executes a strictly-local tommand through<br/>
/// <see cref="IIndependentLocalTypermediaNavigator"/>, which commits it in a unit of work of its own.</remarks>
///<remarks>A handler that takes a <see cref="CancellationToken"/> receives the token of the call it serves, which<br/>
/// <see cref="IRemoteTypermediaCall"/> also gives: cancelled at the call's deadline, when its caller cancels or disconnects, or when<br/>
/// the endpoint is forced to stop. That deadline is the time limit of the handler: the caller gets a<br/>
/// <see cref="TessageOutcomeUnknownException"/> at it, while the handler runs on until it returns.</remarks>
///<remarks>The forms that take the handler's dependencies as parameters, resolved from its scope, are the extension methods of<br/>
/// <see cref="INonTransactionalTypermediaTommandHandlerRegistrarMI"/>.</remarks>
public interface INonTransactionalTypermediaTommandHandlerRegistrar
{
   //review-naming: INonTransactionalTypermediaTommandHandlerRegistrar, the registrar of INonTransactionalTypermediaTommand's handlers (Claude, 2026-12-11).

   ///<summary>Registers the handler for <typeparamref name="TTommand"/>, a non-transactional tommand whose type declares no result.<br/>
   /// The handler receives the scope its execution runs in, with no transaction, and the token of the call it serves.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IScopeResolver, CancellationToken, Task> handler) where TTommand : INonTransactionalTypermediaTommand;

   ///<summary>The form of <see cref="ForTommand{TTommand}(Func{TTommand,IScopeResolver,CancellationToken,Task})"/> for a handler<br/>
   /// that waits on nothing it could give up.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IScopeResolver, Task> handler) where TTommand : INonTransactionalTypermediaTommand
      => ForTommand<TTommand>((tommand, scope, _) => handler(tommand, scope));

   ///<summary>Registers a synchronous handler for <typeparamref name="TTommand"/>, which receives its scope and the token of the call<br/>
   /// it serves. A synchronous call, such as <see cref="IRemotableTypermediaNavigator.Post(IRemotableTypermediaTommand,CancellationToken,RemoteCallDeadline?)"/><br/>
   /// to a type its own endpoint serves, runs only a handler registered in a synchronous form.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IScopeResolver, CancellationToken> handler) where TTommand : INonTransactionalTypermediaTommand;

   ///<summary>The form of <see cref="ForTommand{TTommand}(Action{TTommand,IScopeResolver,CancellationToken})"/> for a handler that<br/>
   /// waits on nothing it could give up.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IScopeResolver> handler) where TTommand : INonTransactionalTypermediaTommand
      => ForTommand<TTommand>((tommand, scope, _) => handler(tommand, scope));

   ///<summary>Registers the handler for <typeparamref name="TTommand"/>, whose result is returned to the caller. The handler receives the<br/>
   /// scope its execution runs in, with no transaction, and the token of the call it serves.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, CancellationToken, Task<TResult>> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class;

   ///<summary>The form of <see cref="ForTommand{TTommand,TResult}(Func{TTommand,IScopeResolver,CancellationToken,Task{TResult}})"/><br/>
   /// for a handler that waits on nothing it could give up.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, Task<TResult>> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class
      => ForTommand<TTommand, TResult>((tommand, scope, _) => handler(tommand, scope));

   ///<summary>Registers a synchronous handler whose result is returned to the caller, and which receives its scope and the token of the call<br/>
   /// it serves. A synchronous call runs only a handler registered in a synchronous form.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, CancellationToken, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class;

   ///<summary>The form of <see cref="ForTommand{TTommand,TResult}(Func{TTommand,IScopeResolver,CancellationToken,TResult})"/> for a<br/>
   /// handler that waits on nothing it could give up.</summary>
   INonTransactionalTypermediaTommandHandlerRegistrar ForTommand<TTommand, TResult>(Func<TTommand, IScopeResolver, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class
      => ForTommand<TTommand, TResult>((tommand, scope, _) => handler(tommand, scope));

   ///<summary>Registers <paramref name="handler"/>, as every form that takes the handler's dependencies as parameters does:<br/>
   /// <see cref="INonTransactionalTypermediaTommandHandlerRegistrarMI"/>.</summary>
   internal INonTransactionalTypermediaTommandHandlerRegistrar Register<TTommand>(TessageHandler<TTommand, IScopeResolver> handler) where TTommand : INonTransactionalTypermediaTommand;

   ///<summary>As <see cref="Register{TTommand}"/>, for a handler that returns a result.</summary>
   internal INonTransactionalTypermediaTommandHandlerRegistrar Register<TTommand, TResult>(TessageHandlerWithResult<TTommand, IScopeResolver, TResult> handler) where TTommand : INonTransactionalTypermediaTommand<TResult> where TResult : class;
}
