using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus;

///<summary>Registers an exactly-once endpoint's deferred tommand handlers: handlers that never run in their sender's unit of<br/>
/// work. The endpoint's inbox handles each tommand sent to one in a unit of work of its own, once the sender has committed,<br/>
/// whether this endpoint sent it or another did. Passed to the<br/>
/// <see cref="ExactlyOnceEndpointBuilder.RegisterDeferredTessageBusHandlers"/> callback and existing only inside it, exactly like<br/>
/// <see cref="ITessageBusHandlerRegistrar"/>.</summary>
///<remarks>What it is for: work of several steps, each of which must be durable, such as a step that waits on something<br/>
/// outside the database. Each step's handler sends the next step to the endpoint itself, and each commits on its own: once a<br/>
/// step's sender has committed, the step is sure to be handled, across crashes and restarts, and the sender never waits for it<br/>
/// nor sees it fail. A tevent handler that takes part in a deferred handler's execution, by handling what it publishes, runs in<br/>
/// the deferred handler's unit of work, as in any sender's.</remarks>
///<remarks>A tommand the endpoint sends itself is admitted to the endpoint's own inbox in the sender's transaction: no outbox,<br/>
/// no transport. The endpoint handles what it sends itself exactly once, by default in the order the senders committed<br/>
/// (<see cref="HandlingOrder"/>), and retries a<br/>
/// handler while it fails, for as long as the endpoint's <see cref="RetryPolicy"/> allows, as it does any tommand its<br/>
/// inbox handles. Sending one is rejected before the endpoint has started and once its stop has ended. One sent while the<br/>
/// endpoint stops is handled by its next start.</remarks>
public interface IDeferredTommandHandlerRegistrar
{
   //review-naming: IDeferredTommandHandlerRegistrar, after Magnus's choice of Deferred (2026-11-27).

   ///<summary>Registers the deferred handler for <typeparamref name="TTommand"/>: the endpoint's inbox runs it in a unit of work of<br/>
   /// its own, once the tommand's sender has committed. A tommand type has one handler, deferred or not: registering a second<br/>
   /// explodes. Only the endpoint's inbox runs a deferred handler, never a synchronous call, so it has only the asynchronous form.</summary>
   ///<param name="handler">The handler: the tommand, the unit of work, and the token of the inbox's handling, cancelled when the<br/>
   /// endpoint's stop no longer waits for its inbox (<see cref="Endpoints.IEndpoint.StopAsync"/>). The handler's unit of work then<br/>
   /// rolls back, and the endpoint's next start handles the tommand again.</param>
   ///<param name="order">Whether the tommands are ordered, handled in the order the endpoint's inbox admitted them. By default<br/>
   /// they do: the inbox handles them one at a time, in the order their senders committed. With <see cref="HandlingOrder.Unordered"/>,<br/>
   /// it handles each as soon as it has capacity, at the same time as anything else: such as the independent steps of<br/>
   /// several flows, none of which should wait for another.</param>
   ///<param name="transactionTimeout">How long the inbox's handling transaction may run before it times out and rolls back,<br/>
   /// which counts as a failed handling attempt: null means the default of 45 seconds. A step that waits longer on something outside the<br/>
   /// database, such as a git worktree removal that takes a minute, needs a longer one. At most<br/>
   /// <see cref="System.Transactions.TransactionManager.MaximumTimeout"/>, 10 minutes unless the process raises it: a longer one<br/>
   /// explodes here. A long transaction holds its connection and its locks for as long as it runs.</param>
   IDeferredTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand;

   ///<summary>The form of <see cref="ForTommand{TTommand}(Func{TTommand,IUnitOfWorkResolver,CancellationToken,Task},HandlingOrder,Nullable{TimeSpan})"/><br/>
   /// for a handler that waits on nothing it could give up.</summary>
   IDeferredTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand
      => ForTommand<TTommand>((tommand, unitOfWork, _) => handler(tommand, unitOfWork), order, transactionTimeout);

   ///<summary>Registers <paramref name="handler"/>, as every form that takes the handler's dependencies as parameters does:<br/>
   /// <see cref="IDeferredTommandHandlerRegistrarMI"/>.</summary>
   internal IDeferredTommandHandlerRegistrar Register<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand;
}
