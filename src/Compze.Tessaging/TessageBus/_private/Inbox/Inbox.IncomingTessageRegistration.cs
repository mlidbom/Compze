using Compze.Internals.Contracts;
using Compze.Internals.Logging;
using Compze.Internals.TransactionsBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Registers consecutive tessages from one sender in a single transaction, then queues new admissions<br/>
   /// for observation and handling. <see cref="SenderRegistrations"/> serializes this whole operation per sender.<br/>
   /// If the sender reconnects between storage and enqueueing, a duplicate must wait until the original is queued.<br/>
   /// Otherwise its acknowledgement could let the next tessage overtake the original.<br/>
   /// Registration failure stops the endpoint (<see cref="TessageRegistrationFailedException"/>). Rejecting subsequent<br/>
   /// requests before releasing the sender prevents redelivery from bypassing a stored but unqueued tessage.<br/>
   /// Recovery queues stored tessages before the transport accepts new requests.</summary>
   sealed class IncomingTessageRegistration
   {
      readonly ITessageStorage _storage;
      readonly TeventObservationDispatcher _observationDispatcher;
      readonly HandlerExecutionEngine _handlerExecutionEngine;
      readonly FatalFailures _fatalFailures;
      readonly EndpointConfiguration _endpoint;
      readonly SenderRegistrations _senderRegistrations = new();
      TessageRegistrationFailedException? _failedRegistration;

      internal IncomingTessageRegistration(ITessageStorage storage, TeventObservationDispatcher observationDispatcher, HandlerExecutionEngine handlerExecutionEngine, FatalFailures fatalFailures, EndpointConfiguration endpoint)
      {
         _storage = storage;
         _observationDispatcher = observationDispatcher;
         _handlerExecutionEngine = handlerExecutionEngine;
         _fatalFailures = fatalFailures;
         _endpoint = endpoint;
      }

      ///<summary>Registers <paramref name="tessages"/> in stream order and enqueues newly admitted tessages.</summary>
      internal Task RegisterAsync(IReadOnlyList<TransportTessage.Incoming> tessages) =>
         _senderRegistrations.RunExclusivelyForSenderAsync(GetSender(tessages), () => RegisterSenderBatchAsync(tessages));

      static EndpointId GetSender(IReadOnlyList<TransportTessage.Incoming> tessages)
      {
         Argument.Assert(tessages.Count > 0);
         var sender = tessages[0].DeliveryStreamPosition._assert().NotNull().SenderEndpointId;
         Argument.Assert(tessages.All(it => it.DeliveryStreamPosition._assert().NotNull().SenderEndpointId == sender),
                         () => "Tessages registered together are of one sender's delivery stream.");
         return sender;
      }

      async Task RegisterSenderBatchAsync(IReadOnlyList<TransportTessage.Incoming> tessages)
      {
         if(Volatile.Read(ref _failedRegistration) is {} failedRegistration) throw new TessageRejectedAfterFailedRegistrationException(tessages[0], failedRegistration);

         State.Assert(tessages.All(it => it.TessageTypeId.Type != typeof(ScheduledTeventPublication)),
                      () => "Only the publishing endpoint can schedule a tevent in its own inbox.");
         this.Log().Debug($"Receiving {tessages.Count} tessage(s), the first {tessages[0].TessageId}");
         var registration = await RegisterInStorageAsync(tessages).caf();
         if(registration.RejectedAt is {} mark) throw new TessageRejectedAwaitingPredecessorException(tessages[0], mark);

         //The dedup shields observers too: observation is dispatched only on a tessage's first registration, never for a redelivery.
         foreach(var (tessage, observerTevent) in registration.NewTessages) EnqueueForObservationAndHandling(tessage, observerTevent);
      }

      async Task<BatchRegistration> RegisterInStorageAsync(IReadOnlyList<TransportTessage.Incoming> tessages)
      {
         var saving = tessages[0];
         try
         {
            //One transaction: the high-water mark's advances and the tessages' rows commit together, or none of them do. A body
            //read for the observers that fails rolls them all back, and the sender can deliver them again after the receiver restarts.
            return await TransactionScopeBX.ExecuteAsync(async () =>
            {
               var admission = await _storage.SaveIncomingTessagesAsync(tessages).caf();
               var registration = new BatchRegistration(admission.RejectedAt);
               for(var index = tessages.Count - admission.NewTessages; index < tessages.Count; index++)
               {
                  saving = tessages[index];
                  registration.NewTessages.Add((saving, CreateObserverTevent(saving)));
               }
               return registration;
            }).caf();
         }
#pragma warning disable CA1031 //The boundary where a failure to register an arriving tessage is surfaced: as a fatal failure, which stops the endpoint.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            throw StopRegistering(TessageRegistrationFailedException.CreateForStorageFailure(_endpoint, saving, failure));
         }
      }

      ///<summary>The tevent to queue for the endpoint's observers, if <paramref name="tessage"/> is an exactly-once tevent any observe:<br/>
      /// read in the transaction that saves it, so that a body that can't be read rolls the registration back.</summary>
      IPublisherTevent<ITevent>? CreateObserverTevent(TransportTessage.Incoming tessage) =>
         tessage.TessageTypeEnum == TransportTessageType.ExactlyOnceTevent && _observationDispatcher.HasMatchingObservers(tessage.TessageTypeId.Type)
            ? PublisherTevent.WrapIfNeeded((ITevent)tessage.GetOrDeserializeTessage())
            : null;

      sealed class BatchRegistration(long? rejectedAt)
      {
         internal long? RejectedAt { get; } = rejectedAt;
         internal List<(TransportTessage.Incoming Tessage, IPublisherTevent<ITevent>? ObserverTevent)> NewTessages { get; } = [];
      }

      void EnqueueForObservationAndHandling(TransportTessage.Incoming tessage, IPublisherTevent<ITevent>? observerTevent)
      {
         try
         {
            if(observerTevent != null) _observationDispatcher.QueueForObservers(observerTevent);

            _handlerExecutionEngine.Enqueue(tessage, tessage.DeliveryStreamPosition._assert().NotNull().SenderEndpointId, HandlingFailureHistory.None);
         }
#pragma warning disable CA1031 //The boundary where a failure to register an arriving tessage is surfaced: as a fatal failure, which stops the endpoint.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            throw StopRegistering(TessageRegistrationFailedException.CreateForPostStorageFailure(_endpoint, tessage, failure));
         }
      }

      ///<summary>Rejects subsequent arrivals, reports the fatal failure and returns <paramref name="failedRegistration"/> for the caller to throw.</summary>
      TessageRegistrationFailedException StopRegistering(TessageRegistrationFailedException failedRegistration)
      {
         Interlocked.CompareExchange(ref _failedRegistration, failedRegistration, null);
         _fatalFailures.Report(failedRegistration);
         return failedRegistration;
      }

      ///<summary>Serializes registration per sender through storage and enqueueing. Different senders can proceed concurrently.</summary>
      sealed class SenderRegistrations
      {
         ///<summary>Senders with registration in progress.</summary>
         readonly IAwaitableThreadShared<HashSet<EndpointId>> _activeSenders = IAwaitableThreadShared.New(new HashSet<EndpointId>());

         ///<summary>Runs <paramref name="registration"/> exclusively for <paramref name="sender"/>, waiting without blocking a thread.</summary>
         internal async Task RunExclusivelyForSenderAsync(EndpointId sender, Func<Task> registration)
         {
            await _activeSenders.UpdateWhenAsync(it => !it.Contains(sender), it => { it.Add(sender); }).caf();
            try
            {
               await registration().caf();
            }
            finally
            {
               _activeSenders.Update(it => { State.Assert(it.Remove(sender)); });
            }
         }
      }
   }
}
