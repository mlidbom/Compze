using System.Diagnostics;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A handler of <typeparamref name="TTessage"/> whose result answers its caller, in the form its registration gave it:<br/>
/// synchronous or asynchronous, as for a <see cref="TessageHandler{TTessage,TContext}"/>, which says why the form is kept.</summary>
///<typeparam name="TTessage">What the handler handles: a tuery, or a tommand that declares a result.</typeparam>
///<typeparam name="TContext">What it runs in: the unit of work or the scope it resolves its dependencies from.</typeparam>
///<typeparam name="TResult">What it answers.</typeparam>
abstract class TessageHandlerWithResult<TTessage, TContext, TResult>
{
   ///<summary>The handler registered in its synchronous form.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Synchronous(Func<TTessage, TContext, TResult> handler) => new SynchronousForm(handler);

   ///<summary>The handler registered in its asynchronous form, which receives the token of the execution it serves.</summary>
   internal static TessageHandlerWithResult<TTessage, TContext, TResult> Asynchronous(Func<TTessage, TContext, CancellationToken, Task<TResult>> handler) => new AsynchronousForm(handler);

   ///<summary>Whether the handler was registered in its synchronous form, so that a synchronous call can run it.</summary>
   internal abstract bool IsSynchronous { get; }

   ///<summary>Runs the handler on the calling thread: only a synchronous one, which the calling synchronous call has made sure of.</summary>
   internal abstract TResult Run(TTessage tessage, TContext context);

   ///<summary>Runs the handler for an asynchronous call: a synchronous one on the calling thread, an asynchronous one with<br/>
   /// <paramref name="cancellationToken"/>.</summary>
   internal abstract Task<TResult> RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken);

   ///<summary>This handler, run for an <typeparamref name="TOther"/> that <paramref name="convert"/> turns into what it handles, and<br/>
   /// answering what <paramref name="answer"/> makes of the tessage and its result, in the same form.</summary>
   internal abstract TessageHandlerWithResult<TOther, TContext, TOtherResult> Adapted<TOther, TOtherResult>(Func<TOther, TTessage> convert, Func<TTessage, TResult, TOtherResult> answer);

   sealed class SynchronousForm : TessageHandlerWithResult<TTessage, TContext, TResult>
   {
      readonly Func<TTessage, TContext, TResult> _handler;

      internal SynchronousForm(Func<TTessage, TContext, TResult> handler) => _handler = handler;

      internal override bool IsSynchronous => true;

      internal override TResult Run(TTessage tessage, TContext context) => _handler(tessage, context);

      internal override Task<TResult> RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken) => Task.FromResult(_handler(tessage, context));

      internal override TessageHandlerWithResult<TOther, TContext, TOtherResult> Adapted<TOther, TOtherResult>(Func<TOther, TTessage> convert, Func<TTessage, TResult, TOtherResult> answer) =>
         TessageHandlerWithResult<TOther, TContext, TOtherResult>.Synchronous((other, context) =>
         {
            var tessage = convert(other);
            return answer(tessage, _handler(tessage, context));
         });
   }

   sealed class AsynchronousForm : TessageHandlerWithResult<TTessage, TContext, TResult>
   {
      readonly Func<TTessage, TContext, CancellationToken, Task<TResult>> _handler;

      internal AsynchronousForm(Func<TTessage, TContext, CancellationToken, Task<TResult>> handler) => _handler = handler;

      internal override bool IsSynchronous => false;

      internal override TResult Run(TTessage tessage, TContext context) =>
         throw new UnreachableException("A synchronous call runs a handler only once it has made sure the handler is synchronous.");

      internal override Task<TResult> RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken) => _handler(tessage, context, cancellationToken);

      internal override TessageHandlerWithResult<TOther, TContext, TOtherResult> Adapted<TOther, TOtherResult>(Func<TOther, TTessage> convert, Func<TTessage, TResult, TOtherResult> answer) =>
         TessageHandlerWithResult<TOther, TContext, TOtherResult>.Asynchronous(async (other, context, cancellationToken) =>
         {
            var tessage = convert(other);
            return answer(tessage, await _handler(tessage, context, cancellationToken).caf());
         });
   }
}
