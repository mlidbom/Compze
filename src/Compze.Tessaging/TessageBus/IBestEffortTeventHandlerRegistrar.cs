using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus;

///<summary>The minimal registrar for tevent subscriptions that do not demand exactly-once delivery — what an<br/>
/// endpoint-declaration's <c>RegisterBestEffortTeventHandlers</c> override receives. Both tiers' declarations offer that<br/>
/// override: best-effort delivery needs no durable vertical. A subscription whose subscribed type demands exactly-once<br/>
/// delivery explodes here at registration, pointing at <c>RegisterExactlyOnceTeventHandlers</c>.</summary>
public interface IBestEffortTeventHandlerRegistrar
{
   ///<summary>Registers a handler for tevents compatible with <typeparamref name="TTevent"/>. The handler receives the<br/>
   /// <see cref="IUnitOfWorkResolver"/> of the unit of work delivering the tevent.</summary>
   ///<remarks>The handler also receives the token of the execution it serves. When the endpoint's inbox handles the tevent, as<br/>
   /// it does every exactly-once tevent published by another endpoint, that is the endpoint's stopping token: cancelled when<br/>
   /// the endpoint's stop no longer waits for its inbox (<see cref="Endpoints.IEndpoint.StopAsync"/>). The handler's unit of work<br/>
   /// then rolls back, and the endpoint's next start handles the tevent again. When the handler takes part in its publisher's<br/>
   /// execution, it is the token the publisher was given (<see cref="IUnitOfWorkTeventPublisher.PublishAsync"/>). A best-effort<br/>
   /// arrival's handlers receive a token that is never cancelled.</remarks>
   ///<param name="handler">The handler: the tevent, the unit of work, and the token of the execution it serves.</param>
   ///<param name="order">Whether the tevents are ordered, handled in the order the endpoint's inbox admitted them, where the<br/>
   /// inbox handles them: the exactly-once tevents published by another endpoint. A tevent is unordered only when every<br/>
   /// handler it runs is. See <see cref="HandlingOrder"/>.</param>
   ///<param name="transactionTimeout">How long the inbox's handling transaction may run before it times out and rolls back,<br/>
   /// which counts as a failed handling attempt: null means the default of 45 seconds. At most<br/>
   /// <see cref="System.Transactions.TransactionManager.MaximumTimeout"/>, 10 minutes unless the process raises it: a longer one<br/>
   /// explodes here. A tevent whose handlers chose several gets the longest of them, the default counting for a handler that chose<br/>
   /// none. It applies where the inbox handles the tevents: one the endpoint itself publishes runs in its publisher's unit of<br/>
   /// work, within that one's timeout.</param>
   IBestEffortTeventHandlerRegistrar ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTevent : ITevent;

   ///<summary>The form of <see cref="ForTevent{TTevent}(Func{TTevent,IUnitOfWorkResolver,CancellationToken,Task},HandlingOrder,Nullable{TimeSpan})"/> for a<br/>
   /// handler that waits on nothing it could give up.</summary>
   IBestEffortTeventHandlerRegistrar ForTevent<TTevent>(Func<TTevent, IUnitOfWorkResolver, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTevent : ITevent
      => ForTevent<TTevent>((tevent, unitOfWork, _) => handler(tevent, unitOfWork), order, transactionTimeout);

   ///<summary>The synchronous form of <see cref="ForTevent{TTevent}(Func{TTevent,IUnitOfWorkResolver,CancellationToken,Task},HandlingOrder,Nullable{TimeSpan})"/>.<br/>
   /// A synchronous publish, such as <see cref="IUnitOfWorkTeventPublisher.Publish"/> and every publish of a taggregate's tevent, runs<br/>
   /// only participation handlers registered in a synchronous form.</summary>
   IBestEffortTeventHandlerRegistrar ForTevent<TTevent>(Action<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTevent : ITevent;

   ///<summary>Registers <paramref name="handler"/>, as every form that takes the handler's dependencies as parameters does:<br/>
   /// <see cref="IBestEffortTeventHandlerRegistrarMI"/>.</summary>
   internal IBestEffortTeventHandlerRegistrar Register<TTevent>(TessageHandler<TTevent, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTevent : ITevent;
}
