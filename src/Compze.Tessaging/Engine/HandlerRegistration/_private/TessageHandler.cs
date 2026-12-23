using System.Diagnostics;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>A handler of <typeparamref name="TTessage"/> that returns no result. A synchronous call requires a<br/>
/// synchronous handler. An asynchronous call can run either form.</summary>
///<remarks>Preserving the registered form makes synchronous calls reject asynchronous handlers consistently,<br/>
/// even when their tasks happen to complete immediately. Blocking on incomplete tasks can starve the thread pool.</remarks>
///<typeparam name="TTessage">What the handler handles.</typeparam>
///<typeparam name="TContext">What it runs in: the unit of work or the scope it resolves its dependencies from.</typeparam>
abstract class TessageHandler<TTessage, TContext>
{
   TessageHandler(IReadOnlyList<Type> dependencies) => Dependencies = dependencies;

   ///<summary>The handler registered in its synchronous form.</summary>
   internal static TessageHandler<TTessage, TContext> Synchronous(Action<TTessage, TContext> handler) => new SynchronousForm(handler, []);

   ///<summary>The handler registered in its synchronous form, with its dependencies as parameters.</summary>
   internal static TessageHandler<TTessage, TContext> Synchronous(BoundHandler<Action<TTessage, TContext>> handler) => new SynchronousForm(handler.Handler, handler.Dependencies);

   ///<summary>The handler registered in its asynchronous form, which receives the token of the execution it serves.</summary>
   internal static TessageHandler<TTessage, TContext> Asynchronous(Func<TTessage, TContext, CancellationToken, Task> handler) => new AsynchronousForm(handler, []);

   ///<summary>The handler registered in its asynchronous form, with its dependencies as parameters, and the token of the execution<br/>
   /// it serves after them.</summary>
   internal static TessageHandler<TTessage, TContext> Asynchronous(BoundHandler<Func<TTessage, TContext, CancellationToken, Task>> handler) => new AsynchronousForm(handler.Handler, handler.Dependencies);

   ///<summary>The handler registered in its asynchronous form, with its dependencies as parameters.</summary>
   internal static TessageHandler<TTessage, TContext> Asynchronous(BoundHandler<Func<TTessage, TContext, Task>> handler) =>
      new AsynchronousForm((tessage, context, _) => handler.Handler(tessage, context), handler.Dependencies);

   ///<summary>The service types the container must supply for the handler to run: see <see cref="BoundHandler{TDelegate}.Dependencies"/>.<br/>
   /// Empty for a handler registered with no dependencies as parameters: what it resolves itself isn't known.</summary>
   internal IReadOnlyList<Type> Dependencies { get; }

   ///<summary>Whether the handler was registered in its synchronous form, so that a synchronous call can run it.</summary>
   internal abstract bool IsSynchronous { get; }

   ///<summary>Runs the handler on the calling thread: only a synchronous one, which the calling synchronous call has made sure of.</summary>
   internal abstract void Run(TTessage tessage, TContext context);

   ///<summary>Runs the handler for an asynchronous call: a synchronous one on the calling thread, an asynchronous one with<br/>
   /// <paramref name="cancellationToken"/>.</summary>
   internal abstract Task RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken);

   ///<summary>This handler, run for an <typeparamref name="TOther"/> that <paramref name="convert"/> turns into what it handles, in the<br/>
   /// same form.</summary>
   internal abstract TessageHandler<TOther, TContext> Adapt<TOther>(Func<TOther, TTessage> convert);

   sealed class SynchronousForm : TessageHandler<TTessage, TContext>
   {
      readonly Action<TTessage, TContext> _handler;

      internal SynchronousForm(Action<TTessage, TContext> handler, IReadOnlyList<Type> dependencies) : base(dependencies) => _handler = handler;

      internal override bool IsSynchronous => true;

      internal override void Run(TTessage tessage, TContext context) => _handler(tessage, context);

      internal override Task RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken)
      {
         _handler(tessage, context);
         return Task.CompletedTask;
      }

      internal override TessageHandler<TOther, TContext> Adapt<TOther>(Func<TOther, TTessage> convert) =>
         new TessageHandler<TOther, TContext>.SynchronousForm((other, context) => _handler(convert(other), context), Dependencies);
   }

   sealed class AsynchronousForm : TessageHandler<TTessage, TContext>
   {
      readonly Func<TTessage, TContext, CancellationToken, Task> _handler;

      internal AsynchronousForm(Func<TTessage, TContext, CancellationToken, Task> handler, IReadOnlyList<Type> dependencies) : base(dependencies) => _handler = handler;

      internal override bool IsSynchronous => false;

      internal override void Run(TTessage tessage, TContext context) =>
         throw new UnreachableException("A synchronous call runs a handler only once it has made sure the handler is synchronous.");

      internal override Task RunAsync(TTessage tessage, TContext context, CancellationToken cancellationToken) => _handler(tessage, context, cancellationToken);

      internal override TessageHandler<TOther, TContext> Adapt<TOther>(Func<TOther, TTessage> convert) =>
         new TessageHandler<TOther, TContext>.AsynchronousForm((other, context, cancellationToken) => _handler(convert(other), context, cancellationToken), Dependencies);
   }
}
