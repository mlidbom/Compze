using System.Diagnostics;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A handler of <typeparamref name="TTessage"/> that returns a result. It preserves the registered form<br/>
/// for the same reason as <see cref="TessageHandler{TTessage,TContext}"/>.</summary>
///<typeparam name="TTessage">What the handler handles: a tuery, or a tommand that declares a result.</typeparam>
///<typeparam name="TContext">What it runs in: the unit of work or the scope it resolves its dependencies from.</typeparam>
///<typeparam name="TResult">The result the handler returns.</typeparam>
abstract class TessageHandlerWithResult<TTessage, TContext, TResult>
{
   TessageHandlerWithResult(IReadOnlyList<Type> dependencies) => Dependencies = dependencies;

   ///<summary>The handler registered in its synchronous form.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Synchronous(Func<TTessage, TContext, TResult> handler) => new SynchronousForm(handler, []);

   ///<summary>The handler registered in its synchronous form, with its dependencies as parameters.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Synchronous(BoundHandler<Func<TTessage, TContext, TResult>> handler) => new SynchronousForm(handler.Handler, handler.Dependencies);

   ///<summary>The handler registered in its asynchronous form, which receives the token of the execution it serves.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Asynchronous(Func<TTessage, TContext, CancellationToken, Task<TResult>> handler) => new AsynchronousForm(handler, []);

   ///<summary>The handler registered in its asynchronous form, with its dependencies as parameters, and the token of the execution<br/>
   /// it serves after them.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Asynchronous(BoundHandler<Func<TTessage, TContext, CancellationToken, Task<TResult>>> handler) => new AsynchronousForm(handler.Handler, handler.Dependencies);

   ///<summary>The handler registered in its asynchronous form, with its dependencies as parameters.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Asynchronous(BoundHandler<Func<TTessage, TContext, Task<TResult>>> handler) =>
      new AsynchronousForm((tessage, context, _) => handler.Handler(tessage, context), handler.Dependencies);

   ///<summary>The service types the container must supply for the handler to run: as <see cref="TessageHandler{TTessage,TContext}.Dependencies"/>.</summary>
   internal IReadOnlyList<Type> Dependencies { get; }

   ///<summary>Whether the handler was registered in its synchronous form, so that a synchronous call can run it.</summary>
   internal abstract bool IsSynchronous { get; }

   ///<summary>Runs the handler on the calling thread: only a synchronous one, which the calling synchronous call has made sure of.</summary>
   internal abstract TResult Run(TTessage tessage, TContext context);

   ///<summary>Runs the handler for an asynchronous call: a synchronous one on the calling thread, an asynchronous one with<br/>
   /// <paramref name="cancellationToken"/>.</summary>
   internal abstract Task<TResult> RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken);

   ///<summary>Adapts the input with <paramref name="convert"/> and the result with <paramref name="convertResult"/>,<br/>
   /// preserving the synchronous or asynchronous form of the handler.</summary>
   internal abstract TessageHandlerWithResult<TOther, TContext, TOtherResult> Adapt<TOther, TOtherResult>(Func<TOther, TTessage> convert, Func<TTessage, TResult, TOtherResult> convertResult);

   sealed class SynchronousForm : TessageHandlerWithResult<TTessage, TContext, TResult>
   {
      readonly Func<TTessage, TContext, TResult> _handler;

      internal SynchronousForm(Func<TTessage, TContext, TResult> handler, IReadOnlyList<Type> dependencies) : base(dependencies) => _handler = handler;

      internal override bool IsSynchronous => true;

      internal override TResult Run(TTessage tessage, TContext context) => _handler(tessage, context);

      internal override Task<TResult> RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken) => Task.FromResult(_handler(tessage, context));

      internal override TessageHandlerWithResult<TOther, TContext, TOtherResult> Adapt<TOther, TOtherResult>(Func<TOther, TTessage> convert, Func<TTessage, TResult, TOtherResult> convertResult) =>
         new TessageHandlerWithResult<TOther, TContext, TOtherResult>.SynchronousForm((other, context) =>
         {
            var tessage = convert(other);
            return convertResult(tessage, _handler(tessage, context));
         }, Dependencies);
   }

   sealed class AsynchronousForm : TessageHandlerWithResult<TTessage, TContext, TResult>
   {
      readonly Func<TTessage, TContext, CancellationToken, Task<TResult>> _handler;

      internal AsynchronousForm(Func<TTessage, TContext, CancellationToken, Task<TResult>> handler, IReadOnlyList<Type> dependencies) : base(dependencies) => _handler = handler;

      internal override bool IsSynchronous => false;

      internal override TResult Run(TTessage tessage, TContext context) =>
         throw new UnreachableException("A synchronous call runs a handler only once it has made sure the handler is synchronous.");

      internal override Task<TResult> RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken) => _handler(tessage, context, cancellationToken);

      internal override TessageHandlerWithResult<TOther, TContext, TOtherResult> Adapt<TOther, TOtherResult>(Func<TOther, TTessage> convert, Func<TTessage, TResult, TOtherResult> convertResult) =>
         new TessageHandlerWithResult<TOther, TContext, TOtherResult>.AsynchronousForm(async (other, context, cancellationToken) =>
         {
            var tessage = convert(other);
            return convertResult(tessage, await _handler(tessage, context, cancellationToken).caf());
         }, Dependencies);
   }
}
