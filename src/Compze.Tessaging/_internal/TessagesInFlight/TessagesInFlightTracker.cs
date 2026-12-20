using System.Diagnostics;
using System.Globalization;
using Compze.Contracts;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Threading.Tasks;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Threading;
using Compze.Threading.Exceptions;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging._internal.TessagesInFlight;

class TessagesInFlightTracker : ITessagesInFlightTracker
{
   readonly IAwaitableThreadShared<TrackerState> _state = IAwaitableThreadShared.New(new TrackerState());

   ///<summary>On disposal the testing host rethrows handling failures that no call to <see cref="AwaitHandlingFailureAsync"/> observed.</summary>
   public IReadOnlyList<Exception> GetUnobservedHandlingExceptions() => _state.Read(it => it.GetUnobservedHandlingExceptions());

   ///<summary>Waits for the earliest unobserved handling failure matching <paramref name="tessageType"/>.<br/>
   /// Each failure is returned once. Throws if <paramref name="timeout"/> expires first.</summary>
   public async Task<HandlingFailure> AwaitHandlingFailureAsync(Type tessageType, WaitTimeout timeout)
   {
      try
      {
         return await _state.UpdateWhenAsync(it => it.HasUnobservedHandlingFailure(tessageType),
                                                      it => it.RemoveFirstUnobservedHandlingFailure(tessageType),
                                                      timeout: timeout).caf();
      }
      catch(AwaitingConditionTimeoutException e)
      {
         throw _state.Read(it => new AwaitHandlingFailureTimeoutException(innerException: e, awaitedTessageType: tessageType, timeout: timeout,
                                                                                    unobservedHandlingFailures: it.GetUnobservedHandlingFailures(), tessagesInFlight: it.GetTessagesInFlight()));
      }
   }

   public async Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride)
   {
      try
      {
         await _state.AwaitAsync(it => it.HasNoTessagesInFlight(), timeout: timeoutOverride ?? WaitTimeout.Seconds(10)).caf();
      }
      catch(AwaitingConditionTimeoutException e)
      {
         throw _state.Read(it => new AwaitNoTessagesInFlightTimeoutException(innerException: e, tessagesInFlight: it.GetTessagesInFlight(), pendingObservations: it.GetPendingObservations(), backlogsBeingLoaded: it.BacklogsBeingLoaded, outboxNumberingsDue: it.OutboxNumberingsDue,
                                                                                      pendingConnectionPeerIds: [..it.PendingConnectionPeerIds]));
      }
   }

   public void ExactlyOnceBacklogLoadStarted() => _state.Update(it => it.BacklogsBeingLoaded++);
   public void ExactlyOnceBacklogLoadFinished() => _state.Update(it => it.BacklogsBeingLoaded--);
   public void ConnectionInstallationStarted(EndpointId peerId) => _state.Update(it => it.PendingConnectionPeerIds.Add(peerId));
   public void ConnectionInstallationFinished(EndpointId peerId) => _state.Update(it => State.Assert(it.PendingConnectionPeerIds.Remove(peerId)));
   public void OutboxNumberingDue() => _state.Update(it => it.OutboxNumberingsDue++);
   public void OutboxNumberingRan() => _state.Update(it => it.OutboxNumberingsDue--);

   public void QueuedForBestEffortDelivery(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId) =>
      _state.Update(it => it.QueuedForBestEffortDelivery(transportTessage, remoteEndpointId));

   public void BestEffortDeliveryEnded(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId) =>
      _state.Update(it => it.DeliveryEnded(transportTessage, remoteEndpointId));

   public void QueuedForExactlyOnceDelivery(TransportTessage.Outgoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamStep) =>
      _state.Update(it => it.QueuedForExactlyOnceDelivery(transportTessage, receiverId, deliveryStreamStep));

   public void ExactlyOnceDeliveryCompleted(TransportTessage.Outgoing transportTessage, EndpointId receiverId) =>
      _state.Update(it => it.DeliveryEnded(transportTessage, receiverId));

   public void EnqueuedForHandling(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingStep) =>
      _state.Update(it => it.EnqueuedForHandling(tessage, handlingEndpointId, handlingStep));

   public void HandlingEnded(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception? exception) =>
      _state.Update(it => it.HandlingEnded(tessage, handlingEndpointId, exception));

   public void HandlingAttemptFailed(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception exception) =>
      _state.Update(it => it.HandlingAttemptFailed(tessage, handlingEndpointId, exception));

   public void TeventObservationQueued(Type wrapperTeventType) => _state.Update(it => it.TeventObservationQueued(wrapperTeventType));

   public void TeventObservationDispatched(Type wrapperTeventType) => _state.Update(it => it.TeventObservationDispatched(wrapperTeventType));

   public class InFlightTessage
   {
      public required TessageId TessageId { get; init; }
      public required string TypeName { get; init; }
      public required string Body { get; init; }
      internal required bool IsBestEffort { get; init; }

      ///<summary>The receivers whose delivery streams still hold the tessage.</summary>
      internal Dictionary<EndpointId, Holding> PendingDeliveries { get; } = [];

      ///<summary>The endpoints that are to handle the tessage, and have not yet.</summary>
      internal Dictionary<EndpointId, Holding> PendingHandlers { get; } = [];

      ///<summary>The latest failed handling attempt's exception at each endpoint retrying the tessage.</summary>
      internal Dictionary<EndpointId, Exception> LastHandlingAttemptFailures { get; } = [];

      internal bool IsInFlight => PendingDeliveries.Count > 0 || PendingHandlers.Count > 0;
   }

   ///<summary>Tracks how long a delivery stream or handler has held a tessage and its current step, if reported.</summary>
   internal sealed class Holding
   {
      readonly DateTime _sinceUtc = DateTime.UtcNow;
      readonly long _since = Stopwatch.GetTimestamp();
      readonly TessageHolderStep? _holderStep;

      ///<summary>A null <paramref name="holderStep"/> means the holder reports no step.</summary>
      internal Holding(TessageHolderStep? holderStep) => _holderStep = holderStep;

      ///<summary>Since when, and what the holder is doing with <paramref name="tessageId"/>, the tessage held: such as "since 23:14:05.123 UTC,<br/>
      /// 9.9 s ago: posting it to the receiver, for 9.8 s".</summary>
      internal string Describe(TessageId tessageId)
      {
         var since = string.Create(CultureInfo.InvariantCulture, $"since {_sinceUtc:HH:mm:ss.fff} UTC, {Stopwatch.GetElapsedTime(_since).TotalSeconds:F1} s ago");
         return _holderStep == null ? since : $"{since}: {_holderStep.Describe(tessageId)}";
      }
   }

   ///<summary>A tessage's handling that failed for good: the endpoint <see cref="EndpointId"/> gave up on it, and marked it failed<br/>
   /// with <see cref="Exception"/>.</summary>
   internal class HandlingFailure
   {
      ///<summary>The type the tessage travelled as: for an exactly-once tevent, the <see cref="IPublisherTevent{TTevent}"/> it<br/>
      /// travelled in.</summary>
      readonly Type _transportTessageType;

      ///<summary>The type of the application tessage, the tevent unwrapped from its <see cref="IPublisherTevent{TTevent}"/>: null<br/>
      /// when no handling attempt deserialized it.</summary>
      readonly Type? _applicationTessageType;

      internal HandlingFailure(TransportTessage.Incoming tessage, EndpointId endpointId, Exception exception)
      {
         _transportTessageType = tessage.TessageTypeId.Type;
         _applicationTessageType = tessage.DeserializedApplicationTessage?.GetType();
         EndpointId = endpointId;
         Exception = exception;
      }

      ///<summary>The endpoint that marked the tessage failed.</summary>
      internal EndpointId EndpointId { get; }

      ///<summary>The exception from the last handling attempt.</summary>
      internal Exception Exception { get; }

      internal string TessageTypeName => (_applicationTessageType ?? _transportTessageType).GetFullNameCompilable();

      ///<summary>Whether the failed tessage is of <paramref name="tessageType"/>: the application tessage is assignable to it, or the<br/>
      /// type it travelled as is, matched as the routing matches it. For a tevent type, the routing matches every<br/>
      /// <see cref="IPublisherTevent{TTevent}"/> of it (<see cref="PublisherTevent.WrapperTypeMatchingAllWrappingsOf"/>), so a<br/>
      /// tevent that failed deserialization still matches the type its wrapper declares.</summary>
      internal bool MatchesTessageType(Type tessageType) =>
         _applicationTessageType?.IsAssignableTo(tessageType) == true
      || GetRoutingType(tessageType).IsAssignableFrom(_transportTessageType);

      static Type GetRoutingType(Type tessageType) => tessageType.Is<ITevent>() ? PublisherTevent.WrapperTypeMatchingAllWrappingsOf(tessageType) : tessageType;
   }

   class TrackerState
   {
      readonly Dictionary<TessageId, InFlightTessage> _trackedTessages = [];

      internal int BacklogsBeingLoaded;
      internal int OutboxNumberingsDue;
      ///<summary>The peer of each connection an endpoint is installing: one entry for each, so a peer two endpoints of the host are<br/>
      /// connecting to is listed twice.</summary>
      internal readonly List<EndpointId> PendingConnectionPeerIds = [];
      readonly Dictionary<Type, int> _pendingObservationsByWrapperTeventType = [];

      readonly List<HandlingFailure> _unobservedHandlingFailures = [];

      internal IReadOnlyList<HandlingFailure> GetUnobservedHandlingFailures() => [.._unobservedHandlingFailures];

      internal IReadOnlyList<Exception> GetUnobservedHandlingExceptions() => [.._unobservedHandlingFailures.Select(it => it.Exception)];

      internal bool HasUnobservedHandlingFailure(Type tessageType) => _unobservedHandlingFailures.Any(it => it.MatchesTessageType(tessageType));

      internal HandlingFailure RemoveFirstUnobservedHandlingFailure(Type tessageType)
      {
         var failure = _unobservedHandlingFailures.First(it => it.MatchesTessageType(tessageType));
         _unobservedHandlingFailures.Remove(failure);
         return failure;
      }

      internal void QueuedForBestEffortDelivery(TransportTessage.Outgoing transportTessage, EndpointId remoteEndpointId) =>
         GetOrAddTessage(transportTessage).PendingDeliveries.Add(remoteEndpointId, new Holding(holderStep: null));

      internal void QueuedForExactlyOnceDelivery(TransportTessage.Outgoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamStep) =>
         GetOrAddTessage(transportTessage).PendingDeliveries.TryAdd(receiverId, new Holding(deliveryStreamStep));

      internal void DeliveryEnded(TransportTessage.Outgoing transportTessage, EndpointId receiverId) =>
         State.Assert(_trackedTessages[transportTessage.TessageId].PendingDeliveries.Remove(receiverId));

      ///<summary>Replaces any previous entry so the timeout report shows the most recently enqueued handling step.</summary>
      internal void EnqueuedForHandling(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingStep) =>
         GetOrAddTessage(tessage).PendingHandlers[handlingEndpointId] = new Holding(handlingStep);

      internal void HandlingEnded(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception? exception)
      {
         if(exception != null)
         {
            _unobservedHandlingFailures.Add(new HandlingFailure(tessage, handlingEndpointId, exception));
         }

         var inFlightTessage = _trackedTessages[tessage.TessageId];
         inFlightTessage.PendingHandlers.Remove(handlingEndpointId);
         inFlightTessage.LastHandlingAttemptFailures.Remove(handlingEndpointId);
      }

      internal void HandlingAttemptFailed(TransportTessage.Incoming tessage, EndpointId handlingEndpointId, Exception exception) =>
         _trackedTessages[tessage.TessageId].LastHandlingAttemptFailures[handlingEndpointId] = exception;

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

      internal bool HasNoTessagesInFlight() => BacklogsBeingLoaded == 0
                                         && OutboxNumberingsDue == 0
                                         && PendingConnectionPeerIds.Count == 0
                                         && _pendingObservationsByWrapperTeventType.Count == 0
                                         && !_trackedTessages.Values.Any(it => it.IsInFlight);

      internal IReadOnlyList<InFlightTessage> GetTessagesInFlight() => [.._trackedTessages.Values.Where(it => it.IsInFlight)];

      internal IReadOnlyDictionary<string, int> GetPendingObservations() =>
         _pendingObservationsByWrapperTeventType.ToDictionary(it => it.Key.FullName ?? it.Key.Name, it => it.Value);

      InFlightTessage GetOrAddTessage(TransportTessage.Outgoing transportTessage) =>
         _trackedTessages.GetOrAdd(transportTessage.TessageId,
                                   () => new InFlightTessage
                                         {
                                            TessageId = transportTessage.TessageId,
                                            IsBestEffort = transportTessage.TessageTypeEnum == TransportTessageType.BestEffortTevent,
                                            TypeName = transportTessage.Type.CanonicalString,
                                            Body = transportTessage.Body
                                         });

      InFlightTessage GetOrAddTessage(TransportTessage.Incoming tessage) =>
         _trackedTessages.GetOrAdd(tessage.TessageId,
                                   () => new InFlightTessage
                                         {
                                            TessageId = tessage.TessageId,
                                            IsBestEffort = tessage.TessageTypeEnum == TransportTessageType.BestEffortTevent,
                                            TypeName = tessage.TessageTypeId.CanonicalString,
                                            Body = tessage.Body
                                         });
   }
}
