using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Engine._private;
using Compze.Tessaging._internal.TessagesInFlight;
using Compze.Tessaging._private.SystemCE.ThreadingCE;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;

///<summary>The receiving half of the best-effort delivery leg — the direct-dispatch counterpart of the inbox: an arriving best-effort<br/>
/// tevent is dispatched through the engine's one executor (<see cref="TessageHandlerExecutor"/>) to this endpoint's subscribed<br/>
/// handlers right here, in its own unit of work, with no store,<br/>
/// no dedup and no retry (see <c>src/Compze.Tessaging/dev_docs/tevent-delivery-model.md</c>). Handlers execute before the transport<br/>
/// acknowledgement is written, so one-tessage-in-flight-per-destination keeps handling in send order.</summary>
class BestEffortTeventDirectDispatcher
{
   public static void RegisterWith(IComponentRegistrar registrar)
      => registrar.Register(Singleton.For<BestEffortTeventDirectDispatcher>()
                                     .CreatedBy((TessageHandlerExecutor executor, TeventObservationDispatcher observationDispatcher, ITessagesInFlightTracker tessagesInFlightTracker, IBackgroundExceptionReporter exceptionReporter, FatalFailures fatalFailures, EndpointConfiguration configuration)
                                                   => new BestEffortTeventDirectDispatcher(executor, observationDispatcher, tessagesInFlightTracker, exceptionReporter, fatalFailures, configuration.Id)));

   readonly TessageHandlerExecutor _executor;
   readonly TeventObservationDispatcher _observationDispatcher;
   readonly ITessagesInFlightTracker _tessagesInFlightTracker;
   readonly IBackgroundExceptionReporter _exceptionReporter;
   readonly FatalFailures _fatalFailures;
   readonly EndpointId _endpointId;

   BestEffortTeventDirectDispatcher(TessageHandlerExecutor executor, TeventObservationDispatcher observationDispatcher, ITessagesInFlightTracker tessagesInFlightTracker, IBackgroundExceptionReporter exceptionReporter, FatalFailures fatalFailures, EndpointId endpointId)
   {
      _executor = executor;
      _observationDispatcher = observationDispatcher;
      _tessagesInFlightTracker = tessagesInFlightTracker;
      _exceptionReporter = exceptionReporter;
      _fatalFailures = fatalFailures;
      _endpointId = endpointId;
   }

   public async Task DispatchAsync(TransportTessage.InComing transportTessage, CancellationToken endpointForcedStop)
   {
      this.Log().Debug($"Direct-dispatching {transportTessage.TessageTypeEnum} tessage {transportTessage.TessageId}");
      try
      {
         var wrappedTevent = PrepareForDispatch(transportTessage);
         await ExecuteHandlersAsync(wrappedTevent, endpointForcedStop).caf();
      }
      finally
      {
         //The handler reporter and FatalFailures carry the failures. The best-effort tevent has no further handling.
         _tessagesInFlightTracker.DoneWith(transportTessage, _endpointId, exception: null);
      }
   }

   ///<summary>A best-effort tevent this endpoint received and handles not at all, as one of a publisher's earlier instance after a<br/>
   /// later instance's delivery started (<see cref="BestEffortDelivery.DeliveringPublisherInstances"/>): nothing further happens with it.</summary>
   public void Dropped(TransportTessage.InComing transportTessage) => _tessagesInFlightTracker.DoneWith(transportTessage, _endpointId, exception: null);

   IPublisherTevent<ITevent> PrepareForDispatch(TransportTessage.InComing transportTessage)
   {
      try
      {
         //todo: review: Why would we need to call wrapped here? We should never have anything unwrapped on the protocol, right?
         //The whole wrapped tevent travels the wire, so a received tevent arrives already wrapped; Wrapped normalizes and passes it through unchanged.
         var wrappedTevent = PublisherTevent.Wrapped((ITevent)transportTessage.DeserializeTessageAndCacheForNextCall());
         //An arriving best-effort tevent is already a committed fact on its publisher: it queues for this endpoint's observers on
         //arrival, before the transactional handling below - dispatched off-thread, per-observer FIFO.
         _observationDispatcher.QueueForObservers(wrappedTevent);
         return wrappedTevent;
      }
      catch(Exception failure)
      {
         _fatalFailures.Report(new InvalidOperationException($"Endpoint {_endpointId} could not prepare best-effort tevent {transportTessage.TessageId} of type {transportTessage.TessageTypeId.Type.FullName} for dispatch.", failure));
         throw;
      }
   }

   async Task ExecuteHandlersAsync(IPublisherTevent<ITevent> wrappedTevent, CancellationToken endpointForcedStop)
   {
      try
      {
         await _executor.ExecuteTeventHandlersInOwnUnitOfWorkAsync(wrappedTevent, endpointForcedStop).caf();
      }
      catch(OperationCanceledException cancelled) when(endpointForcedStop.IsCancellationRequested && cancelled.CancellationToken == endpointForcedStop)
      {
         //An orderly forced stop withdrew this handling. The best-effort delivery has no durable retry.
      }
#pragma warning disable CA1031 //The best-effort tier has no store to retry from: a failed handling is reported and the tevent is gone - never bounced to the sender, whose delivery already succeeded and who has nothing durable to redeliver from.
      catch(Exception exception)
#pragma warning restore CA1031
      {
         _exceptionReporter.ReportException(exception);
      }
   }
}
