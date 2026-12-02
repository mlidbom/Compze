using Compze.Contracts;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Threading;
using Compze.Threading.Exceptions;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging._internal.TessagesInFlight;

class TessagesInFlightTracker : ITessagesInFlightTracker
{
   readonly IAwaitableThreadShared<NonThreadSafeImplementation> _implementation = IAwaitableThreadShared.New(new NonThreadSafeImplementation());

   public IReadOnlyList<Exception> GetExceptions() => _implementation.Update(it => it.GetExceptions());

   public async Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride)
   {
      try
      {
         await _implementation.AwaitAsync(it => it.NoTessagesInFlight(), timeout: timeoutOverride ?? WaitTimeout.Seconds(10)).caf();
      }
      catch(AwaitingConditionTimeoutException e)
      {
         throw _implementation.Read(it => new AwaitNoTessagesInFlightTimeoutException(innerException: e, tessagesInFlight: it.GetTessagesInFlight(), pendingObservations: it.GetPendingObservations(), backlogsBeingLoaded: it.BacklogsBeingLoaded));
      }
   }

   public void BeganLoadingExactlyOnceBacklog() => _implementation.Update(it => it.BacklogsBeingLoaded++);
   public void FinishedLoadingExactlyOnceBacklog() => _implementation.Update(it => it.BacklogsBeingLoaded--);

   public void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
      _implementation.Update(it => it.QueuedForBestEffortDelivery(transportTessage, remoteEndpointId));

   public void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId) =>
      _implementation.Update(it => it.QueuedForExactlyOnceDelivery(transportTessage, receiverId));

   public void ExactlyOnceDeliveryCompleted(TransportTessage.OutGoing transportTessage, EndpointId receiverId) =>
      _implementation.Update(it => it.ExactlyOnceDeliveryCompleted(transportTessage, receiverId));

   public void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId) =>
      _implementation.Update(it => it.EnqueuedForHandling(tessage, handlingEndpointId));

   public void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception) =>
      _implementation.Update(it => it.DoneWith(tessage, handlingEndpointId, exception));

   public void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) =>
      _implementation.Update(it => it.FailedTry(tessage, handlingEndpointId, exception));

   public void DroppedBeforeDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
      _implementation.Update(it => it.DroppedBeforeDelivery(transportTessage, remoteEndpointId));

   public void TeventObservationQueued(Type wrapperTeventType) => _implementation.Update(it => it.TeventObservationQueued(wrapperTeventType));

   public void TeventObservationDispatched(Type wrapperTeventType) => _implementation.Update(it => it.TeventObservationDispatched(wrapperTeventType));

   public class InFlightTessage
   {
      public required TessageId TessageId { get; init; }
      public required string TypeName { get; init; }
      public required string Body { get; init; }

      ///<summary>The receivers whose exactly-once delivery streams hold the tessage: their senders are still to deliver it, or<br/>
      /// to mark it as received.</summary>
      internal HashSet<EndpointId> ReceiversItIsBeingDeliveredTo { get; } = [];

      ///<summary>The endpoints that are to handle the tessage, and have not yet.</summary>
      internal HashSet<EndpointId> EndpointsThatAreToHandleIt { get; } = [];

      ///<summary>What the last failed try of the tessage's handling failed with, in each endpoint where its handling is being<br/>
      /// tried again.</summary>
      internal Dictionary<EndpointId, Exception> LastFailedTries { get; } = [];

      internal bool IsInFlight => ReceiversItIsBeingDeliveredTo.Count > 0 || EndpointsThatAreToHandleIt.Count > 0;
   }

   class NonThreadSafeImplementation
   {
      readonly Dictionary<TessageId, InFlightTessage> _trackedTessages = [];

      internal int BacklogsBeingLoaded;
      readonly Dictionary<Type, int> _pendingObservationsByWrapperTeventType = [];

      readonly List<Exception> _busExceptions = [];

      internal IReadOnlyList<Exception> GetExceptions() => [.._busExceptions];

      internal void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
         Tracked(transportTessage).EndpointsThatAreToHandleIt.Add(remoteEndpointId);

      internal void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId) =>
         Tracked(transportTessage).ReceiversItIsBeingDeliveredTo.Add(receiverId);

      internal void ExactlyOnceDeliveryCompleted(TransportTessage.OutGoing transportTessage, EndpointId receiverId) =>
         State.Assert(_trackedTessages[transportTessage.TessageId].ReceiversItIsBeingDeliveredTo.Remove(receiverId));

      internal void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId) =>
         Tracked(tessage).EndpointsThatAreToHandleIt.Add(handlingEndpointId);

      internal void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception)
      {
         if(exception != null)
         {
            _busExceptions.Add(exception);
         }

         var inFlightTessage = _trackedTessages[tessage.TessageId];
         inFlightTessage.EndpointsThatAreToHandleIt.Remove(handlingEndpointId);
         inFlightTessage.LastFailedTries.Remove(handlingEndpointId);
      }

      internal void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) =>
         _trackedTessages[tessage.TessageId].LastFailedTries[handlingEndpointId] = exception;

      internal void DroppedBeforeDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
         _trackedTessages[transportTessage.TessageId].EndpointsThatAreToHandleIt.Remove(remoteEndpointId);

      internal void TeventObservationQueued(Type wrapperTeventType) =>
         _pendingObservationsByWrapperTeventType[wrapperTeventType] = _pendingObservationsByWrapperTeventType.GetValueOrDefault(wrapperTeventType) + 1;

      internal void TeventObservationDispatched(Type wrapperTeventType)
      {
         var remaining = _pendingObservationsByWrapperTeventType[wrapperTeventType] - 1;
         if(remaining == 0)
            _pendingObservationsByWrapperTeventType.Remove(wrapperTeventType);
         else
            _pendingObservationsByWrapperTeventType[wrapperTeventType] = remaining;
      }

      internal bool NoTessagesInFlight() => BacklogsBeingLoaded == 0
                                         && _pendingObservationsByWrapperTeventType.Count == 0
                                         && !_trackedTessages.Values.Any(it => it.IsInFlight);

      internal IReadOnlyList<InFlightTessage> GetTessagesInFlight() => [.._trackedTessages.Values.Where(it => it.IsInFlight)];

      internal IReadOnlyDictionary<string, int> GetPendingObservations() =>
         _pendingObservationsByWrapperTeventType.ToDictionary(it => it.Key.FullName ?? it.Key.Name, it => it.Value);

      InFlightTessage Tracked(TransportTessage.OutGoing transportTessage) =>
         _trackedTessages.GetOrAdd(transportTessage.TessageId,
                                   () => new InFlightTessage
                                         {
                                            TessageId = transportTessage.TessageId,
                                            TypeName = transportTessage.Type.CanonicalString,
                                            Body = transportTessage.Body
                                         });

      InFlightTessage Tracked(TransportTessage.InComing tessage) =>
         _trackedTessages.GetOrAdd(tessage.TessageId,
                                   () => new InFlightTessage
                                         {
                                            TessageId = tessage.TessageId,
                                            TypeName = tessage.TessageTypeId.CanonicalString,
                                            Body = tessage.Body
                                         });
   }
}
