using Compze.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Registers the exactly-once tessages that arrive for the endpoint: saves each, deduplicated and in its pair's<br/>
   /// delivery stream order, then queues a new one for the endpoint's observers and takes it into the handling order.</summary>
   ///<remarks>A registration that fails is a fatal failure (<see cref="TessageRegistrationFailedException"/>), which stops the<br/>
   /// endpoint, and from then on every arriving tessage is refused (<see cref="TessageRefusedAfterAFailedRegistrationException"/>).<br/>
   /// A tessage saved and then lost from the handling order would otherwise be handled after the tessages its sender sent after<br/>
   /// it: the sender, answered with the failure, delivers it again, is told the inbox already has it, and goes on to the next.<br/>
   /// The refusal holds that order by construction, whatever the time the stop takes. The next start's recovery scan takes the<br/>
   /// saved tessage into its place, before the transport serves anything new.</remarks>
   sealed class RegistrationOfArrivingTessages
   {
      readonly ITessageStorage _storage;
      readonly TeventObservationDispatcher _observationDispatcher;
      readonly HandlerExecutionEngine _handlerExecutionEngine;
      readonly FatalFailures _fatalFailures;
      readonly EndpointConfiguration _endpoint;
      TessageRegistrationFailedException? _failedRegistration;

      internal RegistrationOfArrivingTessages(ITessageStorage storage, TeventObservationDispatcher observationDispatcher, HandlerExecutionEngine handlerExecutionEngine, FatalFailures fatalFailures, EndpointConfiguration endpoint)
      {
         _storage = storage;
         _observationDispatcher = observationDispatcher;
         _handlerExecutionEngine = handlerExecutionEngine;
         _fatalFailures = fatalFailures;
         _endpoint = endpoint;
      }

      internal async Task RegisterAsync(TransportTessage.InComing tessage)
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
               //The refusal travels back over the transport as this delivery's failure; the sender's sequence-ordered retry
               //redelivers the stream in order, predecessor first.
               throw new TessageRefusedAwaitingItsPredecessorException(tessage);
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
   }
}
