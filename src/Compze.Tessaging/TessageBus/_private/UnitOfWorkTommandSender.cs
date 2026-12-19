using Compze.Tessaging.Validation._internal;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.UsageGuards;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging.Engine.HandlerRegistration;
using Compze.Tessaging.TessageBus._private.Inbox;
using Compze.Tessaging.TessageBus._private.Outbox;
using Compze.Tessaging.TessageTypes;
using JetBrains.Annotations;
using Compze.UnitOfWork;
using Compze.Internals.UnitOfWork;

namespace Compze.Tessaging.TessageBus._private;

static class UnitOfWorkTommandSenderRegistrar
{
   public static IComponentRegistrar UnitOfWorkTommandSender(this IComponentRegistrar registrar)
      => registrar.Register(_private.UnitOfWorkTommandSender.RegisterWith);
}

///<summary>The <see cref="IUnitOfWorkTommandSender"/>: the tommand sender, which consults the endpoint's<br/>
/// <see cref="TessageHandlerRoster"/> to honor the consistency law. A tommand whose handler is in the roster executes inline,<br/>
/// through the engine's one executor, in the sender's execution — exactly-once by construction: it is one transaction and no<br/>
/// delivery machinery is involved. A tommand whose handler is in the roster and deferred is admitted to the endpoint's own<br/>
/// <see cref="IInbox"/> in the sender's transaction, which handles it in one of its own once the sender has committed. Only a<br/>
/// tommand whose handler lives elsewhere crosses the endpoint boundary, through the <see cref="IOutbox"/>'s durable<br/>
/// exactly-once delivery.</summary>
[UsedImplicitly] class UnitOfWorkTommandSender : IUnitOfWorkTommandSender
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Scoped.For<IUnitOfWorkTommandSender>()
                                  .CreatedBy((TessageHandlerRoster roster, TessageHandlerExecutor executor, AdmissionOfUnitsOfWork admission, IOutbox outbox, IInbox inbox, IScopeResolver scopeResolver)
                                                => new UnitOfWorkTommandSender(roster, executor, admission, outbox, inbox, scopeResolver)));

   readonly TessageHandlerRoster _roster;
   readonly TessageHandlerExecutor _executor;
   readonly AdmissionOfUnitsOfWork _admission;
   readonly IOutbox _outbox;
   readonly IInbox _inbox;
   readonly IScopeResolver _scopeResolver;
   readonly IUsageGuard _contextGuard;

   public UnitOfWorkTommandSender(TessageHandlerRoster roster, TessageHandlerExecutor executor, AdmissionOfUnitsOfWork admission, IOutbox outbox, IInbox inbox, IScopeResolver scopeResolver)
   {
      _roster = roster;
      _executor = executor;
      _admission = admission;
      _outbox = outbox;
      _inbox = inbox;
      _scopeResolver = scopeResolver;
      _contextGuard = new CombinationUsageGuard(new SingleTransactionUsageGuard(this));
   }

   public void Send(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default)
   {
      Argument.NotNull(tommand);
      _contextGuard.EnsureAccessValid();
      AssertCanSend(tommand);
      cancellationToken.ThrowIfCancellationRequested();
      //The consistency law, as for SendAsync.
      if(_roster.DefersTheHandlingOf(tommand.GetType()))
      {
         TessageInspector.AssertValidToExecuteLocally(tommand);
         AdmitTheUnitOfWorkSending(tommand);
         _inbox.AdmitTommandSentToItself(tommand);
      }
      else if(_roster.HandlesTommand(tommand.GetType()))
      {
         TessageInspector.AssertValidToExecuteLocally(tommand);
         _executor.ExecuteTommandHandler(tommand, AdmitTheUnitOfWorkSending(tommand), SynchronousCall.Send);
      }
      else
      {
         TessageInspector.AssertValidToSendRemote(tommand);
         AdmitTheUnitOfWorkSending(tommand);
         _outbox.SendTransactionally(tommand, cancellationToken);
      }
   }

   public async Task SendAsync(IAtLeastOnceTommand tommand, CancellationToken cancellationToken = default)
   {
      Argument.NotNull(tommand);
      _contextGuard.EnsureAccessValid();
      AssertCanSend(tommand);
      //The consistency law: in-boundary is immediate and transactional, unless the handler's registration defers it. Because
      //the roster is fixed per endpoint instance, a given tommand type is always-inline or never-inline for this endpoint -
      //there is no per-send lottery.
      if(_roster.DefersTheHandlingOf(tommand.GetType()))
      {
         TessageInspector.AssertValidToExecuteLocally(tommand);
         AdmitTheUnitOfWorkSending(tommand);
         await _inbox.AdmitTommandSentToItselfAsync(tommand, cancellationToken).caf();
      }
      else if(_roster.HandlesTommand(tommand.GetType()))
      {
         TessageInspector.AssertValidToExecuteLocally(tommand);
         await _executor.ExecuteTommandHandlerAsync(tommand, AdmitTheUnitOfWorkSending(tommand), cancellationToken).caf();
      }
      else
      {
         TessageInspector.AssertValidToSendRemote(tommand);
         AdmitTheUnitOfWorkSending(tommand);
         await _outbox.SendTransactionallyAsync(tommand, cancellationToken).caf();
      }
   }

   ///<summary>Admits the caller's unit of work, which sends <paramref name="tommand"/>, to the engine's<br/>
   /// <see cref="AdmissionOfUnitsOfWork"/>, which refuses it once the endpoint's stop has begun, and returns it. Called once the<br/>
   /// tommand is valid to send, so that a send that breaks a transaction policy says so first.</summary>
   IUnitOfWorkResolver AdmitTheUnitOfWorkSending(IAtLeastOnceTommand tommand)
   {
      var unitOfWork = IUnitOfWorkResolver.InTheAmbientTransaction(_scopeResolver);
      _admission.Admit(unitOfWork, tommand);
      return unitOfWork;
   }

   static void AssertCanSend(IAtLeastOnceTommand tommand) =>
      State.Assert(tommand is IExactlyOnceTommand || tommand is not IMustBeHandledTransactionally,
                   $"{tommand.GetType()} requires transactional handling and must declare {nameof(IExactlyOnceTommand)}.");

}
