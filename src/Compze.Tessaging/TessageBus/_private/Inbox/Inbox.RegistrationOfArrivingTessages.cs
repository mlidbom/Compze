using Compze.Contracts;
using Compze.Internals.Logging;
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

         this.Log().Debug($"Receiving {tessage.TessageTypeEnum} tessage {tessage.TessageId}");
         switch(await SaveAsync(tessage).caf())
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

         QueueForObserversAndTakeIntoTheHandlingOrder(tessage);
      }

      async Task<ITessagingSqlLayer.SaveTessageResult> SaveAsync(TransportTessage.InComing tessage)
      {
         try
         {
            return await _storage.SaveIncomingTessageAsync(tessage).caf();
         }
#pragma warning disable CA1031 //The boundary where a failure to register an arriving tessage is surfaced: as a fatal failure, which stops the endpoint.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            throw StopRegistering(TessageRegistrationFailedException.WhileSaving(_endpoint, tessage, failure));
         }
      }

      void QueueForObserversAndTakeIntoTheHandlingOrder(TransportTessage.InComing tessage)
      {
         try
         {
            //Observation queues at registration: after dedup - so the dedup shields observers from redeliveries - and before the
            //transactional processing the engine schedules. The arriving tevent is already a committed fact on its publisher, so
            //committed-facts-only holds by construction; dispatch is off-thread, per-observer FIFO. Deserialization-frugal: the wrapper
            //type on the envelope answers whether observers match, so an arriving tevent nothing observes is never deserialized here.
            //todo: Whether a tevent whose body this endpoint can't deserialize stops the endpoint, and whether to deserialize it before
            //   it is saved, waits for Magnus's decision on topic 5b08a3db47664fc989b38bc3fddbd2f4, the same question for best-effort
            //   tevents (compze-owner-rep, 2026-12-03). Until then, failing here, after the save, stops the endpoint.
            if(tessage.TessageTypeEnum == TransportTessageType.ExactlyOnceTevent && _observationDispatcher.AnyTeventObserversFor(tessage.TessageTypeId.Type))
               _observationDispatcher.QueueForObservers(PublisherTevent.Wrapped((ITevent)tessage.DeserializeTessageAndCacheForNextCall()));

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
