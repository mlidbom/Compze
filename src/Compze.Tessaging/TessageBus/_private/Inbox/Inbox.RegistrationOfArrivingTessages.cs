using Compze.Contracts;
using Compze.Tessaging._private.Diagnostics;
using Compze.Internals.Logging;
using Compze.Internals.SystemBX.TransactionsBX;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging.TessageTypes;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging.TessageBus._private.Inbox;

partial class Inbox
{
   ///<summary>Registers the exactly-once tessages that arrive for the endpoint, one or more consecutive members of a sender's<br/>
   /// delivery stream at a time: saves them in one transaction, each deduplicated and in its pair's delivery stream order, then<br/>
   /// queues the new ones for the endpoint's observers and takes them into the handling order. It registers what one request of a<br/>
   /// sender carries at a time, in the sender's turn (<see cref="TurnsOfTheSenders"/>).</summary>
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

      ///<summary>Registers <paramref name="tessages"/>, one or more consecutive members of one sender's delivery stream, as one, in the<br/>
      /// sender's turn: saves them in one transaction, each by the rule of its pair's delivery stream, then queues the new ones for the<br/>
      /// endpoint's observers and takes them into the handling order, in their order.</summary>
      internal Task RegisterAsync(IReadOnlyList<TransportTessage.InComing> tessages) =>
         _turnsOfTheSenders.RunInTheTurnOfAsync(TheSenderOf(tessages), () => RegisterInItsSendersTurnAsync(tessages));

      static EndpointId TheSenderOf(IReadOnlyList<TransportTessage.InComing> tessages)
      {
         Argument.Assert(tessages.Count > 0);
         var sender = tessages[0].DeliveryStreamPosition._assert().NotNull().SenderEndpointId;
         Argument.Assert(tessages.All(it => it.DeliveryStreamPosition._assert().NotNull().SenderEndpointId == sender),
                         () => "Tessages registered together are of one sender's delivery stream.");
         return sender;
      }

      async Task RegisterInItsSendersTurnAsync(IReadOnlyList<TransportTessage.InComing> tessages)
      {
         if(Volatile.Read(ref _failedRegistration) is {} failedRegistration) throw new TessageRefusedAfterAFailedRegistrationException(tessages[0], failedRegistration);

         State.Assert(tessages.All(it => it.TessageTypeId.Type != typeof(ScheduledTeventPublication)),
                      () => "Only the publishing endpoint can schedule a tevent in its own inbox.");
         this.Log().Debug($"Receiving {tessages.Count} tessage(s), the first {tessages[0].TessageId}");
         var started = BatchMeasurements.Start();
         var registration = await RegisterInStorageAsync(tessages).caf();
         BatchMeasurements.End("admit", tessages.Count, started);
         //The refusal travels back over the transport as this delivery's failure, with the mark it was refused against: the
         //sender's sequence-ordered retry redelivers the stream in order, predecessor first. Read in the sender's turn, so no
         //admission from this sender has moved the mark since the refusal.
         if(registration.Refused is {} refused) throw new TessageRefusedAwaitingItsPredecessorException(refused, await _storage.GetLastAdmittedSequenceNumberAsync(refused.DeliveryStreamPosition._assert().NotNull().SenderEndpointId).caf());

         //The dedup shields observers too: observation is dispatched only on a tessage's first registration, never for a redelivery.
         foreach(var (tessage, forObservers) in registration.New) QueueForObserversAndTakeIntoTheHandlingOrder(tessage, forObservers);
      }

      async Task<RegistrationTogether> RegisterInStorageAsync(IReadOnlyList<TransportTessage.InComing> tessages)
      {
         var saving = tessages[0];
         try
         {
            //One transaction: the high-water mark's advances and the tessages' rows commit together, or none of them do. A body
            //read for the observers that fails rolls them all back, and the sender can deliver them again after the receiver restarts.
            return await TransactionScopeBX.ExecuteAsync(async () =>
            {
               var registration = new RegistrationTogether();
               var writing = BatchMeasurements.Start();
               //performance: each tessage is admitted with statements of its own, a round trip each. On SQL Server on threadripper that
               //   is 2 to 3 ms a tessage, which decides what a delivery stream gets through (taking-the-sequence-from-committed-rows,
               //   2026-12-14). Admitting a batch in one command would make it cost little more than admitting one tessage.
               foreach(var tessage in tessages)
               {
                  saving = tessage;
                  var result = await _storage.SaveIncomingTessageAsync(tessage).caf();
                  registration.Saved(tessage, result, result == ITessagingSqlLayer.SaveTessageResult.NewTessage ? ForObservers(tessage) : null);
                  if(result == ITessagingSqlLayer.SaveTessageResult.RefusedAwaitingItsPredecessor) break;
               }
               BatchMeasurements.End("inboxWrites", tessages.Count, writing);
               return registration;
            }).caf();
         }
#pragma warning disable CA1031 //The boundary where a failure to register an arriving tessage is surfaced: as a fatal failure, which stops the endpoint.
         catch(Exception failure)
#pragma warning restore CA1031
         {
            throw StopRegistering(TessageRegistrationFailedException.WhileSaving(_endpoint, saving, failure));
         }
      }

      ///<summary>The tevent to queue for the endpoint's observers, if <paramref name="tessage"/> is an exactly-once tevent any observe:<br/>
      /// read in the transaction that saves it, so that a body that can't be read rolls the registration back.</summary>
      IPublisherTevent<ITevent>? ForObservers(TransportTessage.InComing tessage) =>
         tessage.TessageTypeEnum == TransportTessageType.ExactlyOnceTevent && _observationDispatcher.AnyTeventObserversFor(tessage.TessageTypeId.Type)
            ? PublisherTevent.Wrapped((ITevent)tessage.DeserializeTessageAndCacheForNextCall())
            : null;

      ///<summary>What saving tessages registered together came to. By construction it is a run of duplicates, then either new<br/>
      /// tessages to the end or a refusal: each tessage after the first declares the one before it as its predecessor.</summary>
      sealed class RegistrationTogether
      {
         readonly List<(TransportTessage.InComing Tessage, IPublisherTevent<ITevent>? ForObservers)> _new = [];

         internal IReadOnlyList<(TransportTessage.InComing Tessage, IPublisherTevent<ITevent>? ForObservers)> New => _new;
         internal TransportTessage.InComing? Refused { get; private set; }

         internal void Saved(TransportTessage.InComing tessage, ITessagingSqlLayer.SaveTessageResult result, IPublisherTevent<ITevent>? forObservers)
         {
            State.Assert(Refused == null);
            switch(result)
            {
               case ITessagingSqlLayer.SaveTessageResult.NewTessage:
                  _new.Add((tessage, forObservers));
                  break;
               case ITessagingSqlLayer.SaveTessageResult.Duplicate:
                  State.Assert(_new.Count == 0, $"Tessage {tessage.TessageId} is a duplicate, though the inbox has just admitted the one before it.");
                  break;
               case ITessagingSqlLayer.SaveTessageResult.RefusedAwaitingItsPredecessor:
                  State.Assert(_new.Count == 0, $"Tessage {tessage.TessageId} is refused, though the inbox has just admitted the one before it, its declared predecessor.");
                  Refused = tessage;
                  break;
               default:
                  throw new ArgumentOutOfRangeException(nameof(result), result, null);
            }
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
