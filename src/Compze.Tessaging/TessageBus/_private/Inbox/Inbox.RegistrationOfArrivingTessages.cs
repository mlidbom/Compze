using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Registers the exactly-once tessages that arrive for the endpoint: saves each, deduplicated and in its pair's<br/>
   /// delivery stream order, then queues a new one for the endpoint's observers and takes it into the handling order. It<br/>
   /// registers one tessage of a sender at a time, in the sender's turn (<see cref="TurnsOfTheSenders"/>).</summary>
   ///<remarks>The sender's turn is what keeps a sender's tessages in the handling order, and in each observer's queue, in the<br/>
   /// order they were admitted. Without it, a tessage saved and not yet taken into the handling order could be overtaken by its<br/>
   /// successor: the sender's connection breaks, the sender delivers the tessage again on a new connection, is told the inbox<br/>
   /// already has it, and delivers the next, which is saved and taken into the handling order first. In the sender's turn, the<br/>
   /// redelivery is answered only once the tessage it repeats has taken its place.<br/>
   /// A registration that fails is a fatal failure (<see cref="TessageRegistrationFailedException"/>), which stops the<br/>
   /// endpoint, and from then on every arriving tessage is refused (<see cref="TessageRefusedAfterAFailedRegistrationException"/>).<br/>
   /// A tessage saved and then lost from the handling order would otherwise be handled after the tessages its sender sent after<br/>
   /// it: the sender, answered with the failure, delivers it again, is told the inbox already has it, and goes on to the next.<br/>
   /// The refusal, decided in the sender's turn, holds that order by construction, whatever the time the stop takes. The next<br/>
   /// start's recovery scan takes the saved tessage into its place, before the transport serves anything new.</remarks>
   sealed class RegistrationOfArrivingTessages
   {
      readonly ITessageStorage _storage;
      readonly TeventObservationDispatcher _observationDispatcher;
      readonly HandlerExecutionEngine _handlerExecutionEngine;
      readonly FatalFailures _fatalFailures;
      readonly EndpointConfiguration _endpoint;
      readonly TurnsOfTheSenders _turnsOfTheSenders = new();
      TessageRegistrationFailedException? _failedRegistration;

      internal RegistrationOfArrivingTessages(ITessageStorage storage, TeventObservationDispatcher observationDispatcher, HandlerExecutionEngine handlerExecutionEngine, FatalFailures fatalFailures, EndpointConfiguration endpoint)
      {
         _storage = storage;
         _observationDispatcher = observationDispatcher;
         _handlerExecutionEngine = handlerExecutionEngine;
         _fatalFailures = fatalFailures;
         _endpoint = endpoint;
      }

      internal Task RegisterAsync(TransportTessage.InComing tessage) =>
         _turnsOfTheSenders.RunInTheTurnOfAsync(tessage.DeliveryStreamPosition._assert().NotNull().SenderEndpointId, () => RegisterInItsSendersTurnAsync(tessage));

      async Task RegisterInItsSendersTurnAsync(TransportTessage.InComing tessage)
      {
         if(Volatile.Read(ref _failedRegistration) is {} failedRegistration) throw new TessageRefusedAfterAFailedRegistrationException(tessage, failedRegistration);

         State.Assert(tessage.TessageTypeId.Type != typeof(ScheduledTeventPublication),
                      () => "Only the publishing endpoint can schedule a tevent in its own inbox.");
         this.Log().Debug($"Receiving {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
         var (result, forObservers) = await RegisterInStorageAsync(tessage).caf();
         switch(result)
         {
            case ITessagingSqlLayer.SaveTessageResult.Duplicate:
               //The dedup shields observers too: observation is dispatched only on a tessage's first registration, never for a redelivery.
               this.Log().Debug($"Skipping duplicate tessage {tessage.TessageId}");
               return;
            case ITessagingSqlLayer.SaveTessageResult.RefusedAwaitingItsPredecessor:
               //The refusal travels back over the transport as this delivery's failure, with the mark it was refused against: the
               //sender's sequence-ordered retry redelivers the stream in order, predecessor first. Read in the sender's turn, so no
               //admission from this sender has moved the mark since the refusal.
               throw new TessageRefusedAwaitingItsPredecessorException(tessage, await _storage.GetLastAdmittedSequenceNumberAsync(tessage.DeliveryStreamPosition._assert().NotNull().SenderEndpointId).caf());
         }

         QueueForObserversAndTakeIntoTheHandlingOrder(tessage, forObservers);
      }

      async Task<(ITessagingSqlLayer.SaveTessageResult, IPublisherTevent<ITevent>?)> RegisterInStorageAsync(TransportTessage.InComing tessage)
      {
         try
         {
            if(tessage.TessageTypeEnum != TransportTessageType.ExactlyOnceTevent || !_observationDispatcher.AnyTeventObserversFor(tessage.TessageTypeId.Type))
               return (await _storage.SaveIncomingTessageAsync(tessage).caf(), null);

            //Only a new admission needs its body. If decoding fails, both the row and its admission high-water mark
            //roll back. The sender can deliver it for observation and handling after the receiver restarts.
            return await TransactionScopeCe.ExecuteAsync(async () =>
            {
               var result = await _storage.SaveIncomingTessageAsync(tessage).caf();
               var forObservers = result == ITessagingSqlLayer.SaveTessageResult.NewTessage
                                     ? PublisherTevent.Wrapped((ITevent)tessage.DeserializeTessageAndCacheForNextCall())
                                     : null;
               return (result, forObservers);
            }).caf();
         }
#pragma warning disable CA1031 //The boundary where a failure to register an arriving tessage is surfaced: as a fatal failure, which stops the endpoint.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            throw StopRegistering(TessageRegistrationFailedException.WhileSaving(_endpoint, tessage, failure));
         }
      }

      void QueueForObserversAndTakeIntoTheHandlingOrder(TransportTessage.InComing tessage, IPublisherTevent<ITevent>? forObservers)
      {
         try
         {
            if(forObservers != null) _observationDispatcher.QueueForObservers(forObservers);

            _handlerExecutionEngine.Enqueue(tessage, tessage.DeliveryStreamPosition._assert().NotNull().SenderEndpointId, HandlingFailuresSoFar.None);
         }
#pragma warning disable CA1031 //The boundary where a failure to register an arriving tessage is surfaced: as a fatal failure, which stops the endpoint.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            throw StopRegistering(TessageRegistrationFailedException.AfterSaving(_endpoint, tessage, failure));
         }
      }

      ///<summary>Refuses every arriving tessage from now on, and reports <paramref name="failedRegistration"/> as a fatal failure,<br/>
      /// which stops the endpoint. Answers it, for the caller to throw.</summary>
      TessageRegistrationFailedException StopRegistering(TessageRegistrationFailedException failedRegistration)
      {
         Interlocked.CompareExchange(ref _failedRegistration, failedRegistration, null);
         _fatalFailures.Report(failedRegistration);
         return failedRegistration;
      }

      ///<summary>Each sender's turn to have a tessage registered: one registration of a sender's tessages at a time, from before<br/>
      /// it is saved until it has taken its place in the handling order and in the observers' queues. The registrations of<br/>
      /// different senders don't wait for each other.</summary>
      sealed class TurnsOfTheSenders
      {
         ///<summary>The senders one of whose tessages is being registered.</summary>
         readonly IAwaitableThreadShared<HashSet<EndpointId>> _sendersInTheirTurn = IAwaitableThreadShared.New(new HashSet<EndpointId>());

         ///<summary>Runs <paramref name="registration"/> in <paramref name="sender"/>'s turn, once no other tessage of the sender is<br/>
         /// being registered, holding no thread while it waits.</summary>
         internal async Task RunInTheTurnOfAsync(EndpointId sender, Func<Task> registration)
         {
            await _sendersInTheirTurn.UpdateWhenAsync(it => !it.Contains(sender), it => { it.Add(sender); }).caf();
            try
            {
               await registration().caf();
            }
            finally
            {
               _sendersInTheirTurn.Update(it => { State.Assert(it.Remove(sender)); });
            }
         }
      }
   }
}
