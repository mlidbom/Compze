using System.Diagnostics;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A handler of <typeparamref name="TTessage"/> that answers nothing, in the form its registration gave it: synchronous, which<br/>
/// runs on the calling thread and is done when it returns, or asynchronous, which returns a task. A synchronous call runs only a<br/>
/// synchronous handler; an asynchronous call runs either.</summary>
///<remarks>Why the form is kept: waiting synchronously for an asynchronous handler needs a free thread-pool thread to finish it, and<br/>
/// stalls while the pool is busy. Going by the form the handler was registered in, not by whether its task happens to be complete,<br/>
/// makes a synchronous call that meets an asynchronous handler fail the same way every time, with or without load.</remarks>
///<typeparam name="TTessage">What the handler handles.</typeparam>
///<typeparam name="TContext">What it runs in: the unit of work or the scope it resolves its dependencies from.</typeparam>
abstract class TessageHandler<TTessage, TContext>
{
   ///<summary>The handler registered in its synchronous form.</summary>
   internal static TessageHandler<TTessage, TContext> Synchronous(Action<TTessage, TContext> handler) => new SynchronousForm(handler);

   ///<summary>The handler registered in its asynchronous form, which receives the token of the execution it serves.</summary>
   internal static TessageHandler<TTessage, TContext> Asynchronous(Func<TTessage, TContext, CancellationToken, Task> handler) => new AsynchronousForm(handler);

   ///<summary>Whether the handler was registered in its synchronous form, so that a synchronous call can run it.</summary>
   internal abstract bool IsSynchronous { get; }

   ///<summary>Runs the handler on the calling thread: only a synchronous one, which the calling synchronous call has made sure of.</summary>
   internal abstract void Run(TTessage tessage, TContext context);

   ///<summary>Runs the handler for an asynchronous call: a synchronous one on the calling thread, an asynchronous one with<br/>
   /// <paramref name="cancellationToken"/>.</summary>
   internal abstract Task RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken);

   ///<summary>This handler, run for an <typeparamref name="TOther"/> that <paramref name="convert"/> turns into what it handles, in the<br/>
   /// same form.</summary>
   internal abstract TessageHandler<TOther, TContext> Taking<TOther>(Func<TOther, TTessage> convert);

   sealed class SynchronousForm : TessageHandler<TTessage, TContext>
   {
      readonly Action<TTessage, TContext> _handler;

      internal SynchronousForm(Action<TTessage, TContext> handler) => _handler = handler;

      internal override bool IsSynchronous => true;

      internal override void Run(TTessage tessage, TContext context) => _handler(tessage, context);

      internal override Task RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken)
      {
         _handler(tessage, context);
         return Task.CompletedTask;
      }

      internal override TessageHandler<TOther, TContext> Taking<TOther>(Func<TOther, TTessage> convert) =>
         TessageHandler<TOther, TContext>.Synchronous((other, context) => _handler(convert(other), context));
   }

   sealed class AsynchronousForm : TessageHandler<TTessage, TContext>
   {
      readonly Func<TTessage, TContext, CancellationToken, Task> _handler;

      internal AsynchronousForm(Func<TTessage, TContext, CancellationToken, Task> handler) => _handler = handler;

      internal override bool IsSynchronous => false;

      internal override void Run(TTessage tessage, TContext context) =>
         throw new UnreachableException("A synchronous call runs a handler only once it has made sure the handler is synchronous.");

      internal override Task RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken) => _handler(tessage, context, cancellationToken);

      internal override TessageHandler<TOther, TContext> Taking<TOther>(Func<TOther, TTessage> convert) =>
         TessageHandler<TOther, TContext>.Asynchronous((other, context, cancellationToken) => _handler(convert(other), context, cancellationToken));
   }
}
