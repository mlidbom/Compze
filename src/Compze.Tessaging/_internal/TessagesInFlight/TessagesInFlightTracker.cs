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
   readonly IAwaitableThreadShared<NonThreadSafeImplementation> _implementation = IAwaitableThreadShared.New(new NonThreadSafeImplementation());

   ///<summary>What each tessage's handling that failed for good, and that no call of <see cref="AwaitHandlingFailureAsync"/> took,<br/>
   /// failed with: the failures nothing awaited, which the testing host rethrows as it is disposed.</summary>
   public IReadOnlyList<Exception> ExceptionsOfTheHandlingFailuresNotAwaited() => _implementation.Read(it => it.ExceptionsOfTheHandlingFailuresNotAwaited());

   ///<summary>Completes when an endpoint has marked failed a tessage of <paramref name="tessageType"/>, or of a type assignable to it<br/>
   /// (<see cref="HandlingFailure.IsOf"/>), and takes that failure, so that it is no longer one nothing awaited. A failure that<br/>
   /// came before the call is taken at once, the earliest first; each is taken once. Throws when <paramref name="timeout"/> passes<br/>
   /// first.</summary>
   public async Task<HandlingFailure> AwaitHandlingFailureAsync(Type tessageType, WaitTimeout timeout)
   {
      try
      {
         return await _implementation.UpdateWhenAsync(it => it.HasAHandlingFailureNotAwaitedOf(tessageType),
                                                      it => it.TakeTheEarliestHandlingFailureNotAwaitedOf(tessageType),
                                                      timeout: timeout).caf();
      }
      catch(AwaitingConditionTimeoutException e)
      {
         throw _implementation.Read(it => new AwaitHandlingFailureTimeoutException(innerException: e, awaitedTessageType: tessageType, timeout: timeout,
                                                                                    handlingFailuresNotAwaited: it.HandlingFailuresNotAwaited(), tessagesInFlight: it.GetTessagesInFlight()));
      }
   }

   public async Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride)
   {
      try
      {
         await _implementation.AwaitAsync(it => it.NoTessagesInFlight(), timeout: timeoutOverride ?? WaitTimeout.Seconds(10)).caf();
      }
      catch(AwaitingConditionTimeoutException e)
      {
         throw _implementation.Read(it => new AwaitNoTessagesInFlightTimeoutException(innerException: e, tessagesInFlight: it.GetTessagesInFlight(), pendingObservations: it.GetPendingObservations(), backlogsBeingLoaded: it.BacklogsBeingLoaded, outboxNumberingsDue: it.OutboxNumberingsDue,
                                                                                      peersOfTheConnectionsBeingInstalled: [..it.PeersOfTheConnectionsBeingInstalled]));
      }
   }

   public void BeganLoadingExactlyOnceBacklog() => _implementation.Update(it => it.BacklogsBeingLoaded++);
   public void FinishedLoadingExactlyOnceBacklog() => _implementation.Update(it => it.BacklogsBeingLoaded--);
   public void BeganInstallingAConnectionTo(EndpointId peerId) => _implementation.Update(it => it.PeersOfTheConnectionsBeingInstalled.Add(peerId));
   public void FinishedInstallingAConnectionTo(EndpointId peerId) => _implementation.Update(it => State.Assert(it.PeersOfTheConnectionsBeingInstalled.Remove(peerId)));
   public void OutboxNumberingDue() => _implementation.Update(it => it.OutboxNumberingsDue++);
   public void OutboxNumberingRan() => _implementation.Update(it => it.OutboxNumberingsDue--);

   public void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
      _implementation.Update(it => it.QueuedForBestEffortDelivery(transportTessage, remoteEndpointId));

   public void BestEffortDeliveryEnded(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
      _implementation.Update(it => it.DeliveryEnded(transportTessage, remoteEndpointId));

   public void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamsStep) =>
      _implementation.Update(it => it.QueuedForExactlyOnceDelivery(transportTessage, receiverId, deliveryStreamsStep));

   public void ExactlyOnceDeliveryCompleted(TransportTessage.OutGoing transportTessage, EndpointId receiverId) =>
      _implementation.Update(it => it.DeliveryEnded(transportTessage, receiverId));

   public void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingsStep) =>
      _implementation.Update(it => it.EnqueuedForHandling(tessage, handlingEndpointId, handlingsStep));

   public void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception) =>
      _implementation.Update(it => it.DoneWith(tessage, handlingEndpointId, exception));

   public void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) =>
      _implementation.Update(it => it.FailedTry(tessage, handlingEndpointId, exception));

   public void TeventObservationQueued(Type wrapperTeventType) => _implementation.Update(it => it.TeventObservationQueued(wrapperTeventType));

   public void TeventObservationDispatched(Type wrapperTeventType) => _implementation.Update(it => it.TeventObservationDispatched(wrapperTeventType));

   public class InFlightTessage
   {
      public required TessageId TessageId { get; init; }
      public required string TypeName { get; init; }
      public required string Body { get; init; }
      internal required bool IsBestEffort { get; init; }

      ///<summary>The receivers whose delivery streams still hold the tessage.</summary>
      internal Dictionary<EndpointId, Holding> ReceiversItIsBeingDeliveredTo { get; } = [];

      ///<summary>The endpoints that are to handle the tessage, and have not yet.</summary>
      internal Dictionary<EndpointId, Holding> EndpointsThatAreToHandleIt { get; } = [];

      ///<summary>What the last failed try of the tessage's handling failed with, in each endpoint where its handling is being<br/>
      /// tried again.</summary>
      internal Dictionary<EndpointId, Exception> LastFailedTries { get; } = [];

      internal bool IsInFlight => ReceiversItIsBeingDeliveredTo.Count > 0 || EndpointsThatAreToHandleIt.Count > 0;
   }

   ///<summary>A holding of a tessage in flight, by a sender's delivery stream or by an endpoint that is to handle it: since<br/>
   /// when the tracker was told of it, and what the holder is doing, where the holder tells.</summary>
   internal sealed class Holding
   {
      readonly DateTime _sinceUtc = DateTime.UtcNow;
      readonly long _since = Stopwatch.GetTimestamp();
      readonly TessageHolderStep? _holdersStep;

      ///<summary>A holding whose holder tells what it is doing through <paramref name="holdersStep"/>, or doesn't, with null.</summary>
      internal Holding(TessageHolderStep? holdersStep) => _holdersStep = holdersStep;

      ///<summary>Since when, and what the holder is doing with <paramref name="tessageId"/>, the tessage held: such as "since 23:14:05.123 UTC,<br/>
      /// 9.9 s ago: posting it to the receiver, for 9.8 s".</summary>
      internal string DescribedFor(TessageId tessageId)
      {
         var since = string.Create(CultureInfo.InvariantCulture, $"since {_sinceUtc:HH:mm:ss.fff} UTC, {Stopwatch.GetElapsedTime(_since).TotalSeconds:F1} s ago");
         return _holdersStep == null ? since : $"{since}: {_holdersStep.DescribedFor(tessageId)}";
      }
   }

   ///<summary>A tessage's handling that failed for good: the endpoint <see cref="EndpointId"/> gave up on it, and marked it failed<br/>
   /// with <see cref="Exception"/>.</summary>
   internal class HandlingFailure
   {
      ///<summary>The type the tessage travelled as: for an exactly-once tevent, the <see cref="IPublisherTevent{TTevent}"/> it<br/>
      /// travelled in.</summary>
      readonly Type _typeItTravelledAs;

      ///<summary>The type of the application tessage, the tevent unwrapped from its <see cref="IPublisherTevent{TTevent}"/>: null<br/>
      /// when no try deserialized it.</summary>
      readonly Type? _applicationTessageType;

      internal HandlingFailure(TransportTessage.InComing tessage, EndpointId endpointId, Exception exception)
      {
         _typeItTravelledAs = tessage.TessageTypeId.Type;
         _applicationTessageType = tessage.DeserializedApplicationTessage?.GetType();
         EndpointId = endpointId;
         Exception = exception;
      }

      ///<summary>The endpoint that marked the tessage failed.</summary>
      internal EndpointId EndpointId { get; }

      ///<summary>What the last try of the tessage's handling failed with.</summary>
      internal Exception Exception { get; }

      internal string TessageTypeName => (_applicationTessageType ?? _typeItTravelledAs).GetFullNameCompilable();

      ///<summary>Whether the failed tessage is of <paramref name="tessageType"/>: the application tessage is assignable to it, or the<br/>
      /// type it travelled as is, matched as the routing matches it. For a tevent type, the routing matches every<br/>
      /// <see cref="IPublisherTevent{TTevent}"/> of it (<see cref="PublisherTevent.WrapperTypeMatchingAllWrappingsOf"/>), so a<br/>
      /// tevent no try deserialized matches the type its wrapper declares.</summary>
      internal bool IsOf(Type tessageType) =>
         _applicationTessageType?.IsAssignableTo(tessageType) == true
      || TypeTheRoutingMatches(tessageType).IsAssignableFrom(_typeItTravelledAs);

      static Type TypeTheRoutingMatches(Type tessageType) => tessageType.Is<ITevent>() ? PublisherTevent.WrapperTypeMatchingAllWrappingsOf(tessageType) : tessageType;
   }

   class NonThreadSafeImplementation
   {
      readonly Dictionary<TessageId, InFlightTessage> _trackedTessages = [];

      internal int BacklogsBeingLoaded;
      internal int OutboxNumberingsDue;
      ///<summary>The peer of each connection an endpoint is installing: one entry for each, so a peer two endpoints of the host are<br/>
      /// connecting to is listed twice.</summary>
      internal readonly List<EndpointId> PeersOfTheConnectionsBeingInstalled = [];
      readonly Dictionary<Type, int> _pendingObservationsByWrapperTeventType = [];

      readonly List<HandlingFailure> _handlingFailuresNotAwaited = [];

      internal IReadOnlyList<HandlingFailure> HandlingFailuresNotAwaited() => [.._handlingFailuresNotAwaited];

      internal IReadOnlyList<Exception> ExceptionsOfTheHandlingFailuresNotAwaited() => [.._handlingFailuresNotAwaited.Select(it => it.Exception)];

      internal bool HasAHandlingFailureNotAwaitedOf(Type tessageType) => _handlingFailuresNotAwaited.Any(it => it.IsOf(tessageType));

      internal HandlingFailure TakeTheEarliestHandlingFailureNotAwaitedOf(Type tessageType)
      {
         var failure = _handlingFailuresNotAwaited.First(it => it.IsOf(tessageType));
         _handlingFailuresNotAwaited.Remove(failure);
         return failure;
      }

      internal void QueuedForBestEffortDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
         Tracked(transportTessage).ReceiversItIsBeingDeliveredTo.Add(remoteEndpointId, new Holding(holdersStep: null));

      internal void QueuedForExactlyOnceDelivery(TransportTessage.OutGoing transportTessage, EndpointId receiverId, TessageHolderStep deliveryStreamsStep) =>
         Tracked(transportTessage).ReceiversItIsBeingDeliveredTo.TryAdd(receiverId, new Holding(deliveryStreamsStep));

      internal void DeliveryEnded(TransportTessage.OutGoing transportTessage, EndpointId receiverId) =>
         State.Assert(_trackedTessages[transportTessage.TessageId].ReceiversItIsBeingDeliveredTo.Remove(receiverId));

      ///<summary>Replaces a holding of the endpoint's already tracked: the handling of the tessage it enqueued last is the one that tells.</summary>
      internal void EnqueuedForHandling(TransportTessage.InComing tessage, EndpointId handlingEndpointId, TessageHolderStep? handlingsStep) =>
         Tracked(tessage).EndpointsThatAreToHandleIt[handlingEndpointId] = new Holding(handlingsStep);

      internal void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception)
      {
         if(exception != null)
         {
            _handlingFailuresNotAwaited.Add(new HandlingFailure(tessage, handlingEndpointId, exception));
         }

         var inFlightTessage = _trackedTessages[tessage.TessageId];
         inFlightTessage.EndpointsThatAreToHandleIt.Remove(handlingEndpointId);
         inFlightTessage.LastFailedTries.Remove(handlingEndpointId);
      }

      internal void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) =>
         _trackedTessages[tessage.TessageId].LastFailedTries[handlingEndpointId] = exception;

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
                                         && OutboxNumberingsDue == 0
                                         && PeersOfTheConnectionsBeingInstalled.Count == 0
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
                                            IsBestEffort = transportTessage.TessageTypeEnum == TransportTessageType.BestEffortTevent,
                                            TypeName = transportTessage.Type.CanonicalString,
                                            Body = transportTessage.Body
                                         });

      InFlightTessage Tracked(TransportTessage.InComing tessage) =>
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
