using System.Transactions;
using Compze.Internals.Contracts;
using Compze.Internals.TransactionsBX;
using Compze.Tessaging.TessageBus;

namespace Compze.Tessaging.Engine.HandlerRegistration._private;

///<summary>What a handler's registration chose about how an exactly-once endpoint's inbox handles its tessages: the<br/>
/// <see cref="HandlingOrder"/>, and how long the handling's transaction may run before it times out and rolls back.</summary>
sealed class InboxHandlingChoices
{
   ///<summary>Ordered handling with a transaction timeout of <see cref="TransactionScopeBX.DefaultTimeout"/>.</summary>
   internal static readonly InboxHandlingChoices Default = new(HandlingOrder.Ordered, TransactionScopeBX.DefaultTimeout);

   InboxHandlingChoices(HandlingOrder order, TimeSpan transactionTimeout)
   {
      Order = order;
      TransactionTimeout = transactionTimeout;
   }

   internal HandlingOrder Order { get; }

   ///<summary>How long the inbox's handling transaction may run before it times out and rolls back.</summary>
   internal TimeSpan TransactionTimeout { get; }

   ///<summary>A null <paramref name="transactionTimeout"/> selects <see cref="TransactionScopeBX.DefaultTimeout"/>.<br/>
   /// Rejects nonpositive timeouts and those that <see cref="TransactionManager.MaximumTimeout"/> would shorten.</summary>
   internal static InboxHandlingChoices Create(HandlingOrder order, TimeSpan? transactionTimeout)
   {
      if(transactionTimeout is not {} timeout) return new InboxHandlingChoices(order, TransactionScopeBX.DefaultTimeout);

      Argument.Assert(timeout > TimeSpan.Zero, $"A handler's transaction timeout must be longer than zero, and was {timeout}.");
      Argument.Assert(IsWithinMaximumTimeout(timeout),
                      $"A handler's transaction timeout of {timeout} is longer than {nameof(TransactionManager)}.{nameof(TransactionManager.MaximumTimeout)}, {TransactionManager.MaximumTimeout}, which would silently shorten it. Raise {nameof(TransactionManager)}.{nameof(TransactionManager.MaximumTimeout)}, process-wide, before declaring the handler.");
      return new InboxHandlingChoices(order, timeout);

      //A maximum of zero is no maximum.
      static bool IsWithinMaximumTimeout(TimeSpan timeout) => TransactionManager.MaximumTimeout == TimeSpan.Zero || timeout <= TransactionManager.MaximumTimeout;
   }

   ///<summary>Combines <paramref name="handlerChoices"/> for the handlers that run in one unit of work.<br/>
   /// The tevent is unordered only if it has handlers and all of them select unordered handling. With no handlers,<br/>
   /// commit order still matters to observers. The longest handler timeout applies.</summary>
   internal static InboxHandlingChoices FromTeventHandlers(IReadOnlyCollection<InboxHandlingChoices> handlerChoices) =>
      handlerChoices.Count == 0
         ? Default
         : new InboxHandlingChoices(handlerChoices.All(it => it.Order == HandlingOrder.Unordered) ? HandlingOrder.Unordered : HandlingOrder.Ordered,
                                    handlerChoices.Max(it => it.TransactionTimeout));
}
