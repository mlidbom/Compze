using Compze.Tessaging.Engine.HandlerRegistration._private;
using Compze.Tessaging.TessageTypes;
using Compze.UnitOfWork;

namespace Compze.Tessaging.TessageBus;

///<summary>The minimal registrar for exactly-once tommand handlers — what an endpoint-declaration's<br/>
/// <c>RegisterExactlyOnceTommandHandlers</c> override receives. It shows exactly one verb: registering the handler of an<br/>
/// <see cref="IExactlyOnceTommand"/>, the one tommand kind that is sent through the bus rather than navigated.</summary>
public interface IExactlyOnceTommandHandlerRegistrar
{
   ///<summary>Registers the handler for <typeparamref name="TTommand"/>. The handler receives the <see cref="IUnitOfWorkResolver"/><br/>
   /// of the unit of work its execution IS — a tommand mutates state, so its effects commit or roll back as a whole.<br/>
   /// For a tommand sent with the synchronous Send that runs inline, register the synchronous form.</summary>
   ///<remarks>The handler also receives the token of the execution it serves. When the endpoint's inbox handles the tommand, as<br/>
   /// it does every tommand sent from another endpoint, that is the endpoint's stopping token: cancelled when the endpoint's<br/>
   /// stop no longer waits for its inbox (<see cref="Endpoints.IEndpoint.StopAsync"/>). The handler's unit of work then rolls back,<br/>
   /// and the endpoint's next start handles the tommand again. When the tommand runs inline, in its sender's execution, it is<br/>
   /// the token the sender was given (<see cref="IUnitOfWorkTommandSender.SendAsync"/>).</remarks>
   ///<param name="handler">The handler: the tommand, the unit of work, and the token of the execution it serves.</param>
   ///<param name="order">Whether the tommands are ordered, handled in the order the endpoint's inbox admitted them, where the<br/>
   /// inbox handles them: those sent from another endpoint. See <see cref="HandlingOrder"/>.</param>
   ///<param name="transactionTimeout">How long the inbox's handling transaction may run before it times out and rolls back,<br/>
   /// which counts as a failed handling attempt: null means the default of 45 seconds. At most<br/>
   /// <see cref="System.Transactions.TransactionManager.MaximumTimeout"/>, 10 minutes unless the process raises it: a longer one<br/>
   /// explodes here. It applies where the inbox handles the tommands: one the endpoint itself sends runs in its sender's unit of<br/>
   /// work, within that one's timeout.</param>
   IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, CancellationToken, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand;

   ///<summary>The form of <see cref="ForTommand{TTommand}(Func{TTommand,IUnitOfWorkResolver,CancellationToken,Task},HandlingOrder,Nullable{TimeSpan})"/><br/>
   /// for a handler that waits on nothing it could give up.</summary>
   IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Func<TTommand, IUnitOfWorkResolver, Task> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand
      => ForTommand<TTommand>((tommand, unitOfWork, _) => handler(tommand, unitOfWork), order, transactionTimeout);

   ///<summary>The synchronous form of <see cref="ForTommand{TTommand}(Func{TTommand,IUnitOfWorkResolver,CancellationToken,Task},HandlingOrder,Nullable{TimeSpan})"/>.<br/>
   /// The synchronous <see cref="IUnitOfWorkTommandSender.Send"/> runs inline only a handler registered in this form. An endpoint's<br/>
   /// inbox runs either form.</summary>
   IExactlyOnceTommandHandlerRegistrar ForTommand<TTommand>(Action<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand;

   ///<summary>Registers <paramref name="handler"/>, as every form that takes the handler's dependencies as parameters does:<br/>
   /// <see cref="IExactlyOnceTommandHandlerRegistrarMI"/>.</summary>
   internal IExactlyOnceTommandHandlerRegistrar Register<TTommand>(TessageHandler<TTommand, IUnitOfWorkResolver> handler, HandlingOrder order = HandlingOrder.Ordered, TimeSpan? transactionTimeout = null) where TTommand : IExactlyOnceTommand;
}
