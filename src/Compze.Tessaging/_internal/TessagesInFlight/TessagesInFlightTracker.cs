using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Internals.SystemCE.CollectionsCE.GenericCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.TessagesInFlight;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Threading;
using Compze.Threading.Exceptions;
using Compze.Threading.ResourceAccess;

namespace Compze.Tessaging._internal.TessagesInFlight;

class TessagesInFlightTracker : ITessagesInFlightTracker
{
   readonly IAwaitableThreadShared<NonThreadSafeImplementation> _implementation = IAwaitableThreadShared.New(new NonThreadSafeImplementation());

   public IReadOnlyList<Exception> GetExceptions() => _implementation.Update(it => it.GetExceptions());

   //performance: Do we care about tueries here? Could we exclude them and lessen the contention a lot?
   public void SendingTessageOnTransport(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
      _implementation.Update(it => it.SendingTessageOnTransport(transportTessage, remoteEndpointId));

   public async Task AwaitNoTessagesInFlightAsync(WaitTimeout? timeoutOverride)
   {
      try
      {
         await _implementation.AwaitAsync(it => it.NoTessagesInFlight(), timeout: timeoutOverride ?? WaitTimeout.Seconds(10)).caf();
      }
      catch(AwaitingConditionTimeoutException e)
      {
         throw _implementation.Read(it => new AwaitNoTessagesInFlightTimeoutException(innerException: e, undeliveredTessages: it.GetUndeliveredTessages(), pendingObservations: it.GetPendingObservations()));
      }
   }

   public void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception) =>
      _implementation.Update(it => it.DoneWith(tessage, handlingEndpointId, exception));

   public void AdmittedTessageSentToItself(TransportTessage.InComing tessage, EndpointId endpointId) =>
      _implementation.Update(it => it.AdmittedTessageSentToItself(tessage, endpointId));

   public void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception) =>
      _implementation.Update(it => it.FailedTry(tessage, handlingEndpointId, exception));

   public void Retried(TransportTessage.InComing tessage, EndpointId handlingEndpointId) =>
      _implementation.Update(it => it.Retried(tessage, handlingEndpointId));

   public void DroppedBeforeDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
      _implementation.Update(it => it.DroppedBeforeDelivery(transportTessage, remoteEndpointId));

   public void TeventObservationQueued(Type wrapperTeventType) => _implementation.Update(it => it.TeventObservationQueued(wrapperTeventType));

   public void TeventObservationDispatched(Type wrapperTeventType) => _implementation.Update(it => it.TeventObservationDispatched(wrapperTeventType));

   public class InFlightTessage
   {
      public required TessageId TessageId { get; init; }
      public required string TypeName { get; init; }
      public required string Body { get; init; }
      internal Dictionary<EndpointId, bool> EndpointDeliveryStatus { get; } = [];

      ///<summary>What the last failed try of the tessage's handling failed with, in each endpoint where its handling is being<br/>
      /// tried again.</summary>
      internal Dictionary<EndpointId, Exception> LastFailedTries { get; } = [];
   }

   class NonThreadSafeImplementation
   {
      readonly Dictionary<TessageId, InFlightTessage> _trackedTessages = [];

      readonly Dictionary<Type, int> _pendingObservationsByWrapperTeventType = [];

      readonly List<Exception> _busExceptions = [];

      internal IReadOnlyList<Exception> GetExceptions() => [.._busExceptions];

      internal void SendingTessageOnTransport(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId)
      {
         var inFlightTessage = _trackedTessages.GetOrAdd(transportTessage.TessageId,
                                                         () => new InFlightTessage
                                                               {
                                                                  TessageId = transportTessage.TessageId,
                                                                  TypeName = transportTessage.Type.CanonicalString,
                                                                  Body = transportTessage.Body
                                                               });

         inFlightTessage.EndpointDeliveryStatus.TryAdd(remoteEndpointId, false); //Retrying messages must not reset the status of already delivered messages.
      }

      internal void AdmittedTessageSentToItself(TransportTessage.InComing tessage, EndpointId endpointId) =>
         _trackedTessages.GetOrAdd(tessage.TessageId,
                                   () => new InFlightTessage
                                         {
                                            TessageId = tessage.TessageId,
                                            TypeName = tessage.TessageTypeId.CanonicalString,
                                            Body = tessage.Body
                                         })
                         .EndpointDeliveryStatus.TryAdd(endpointId, false);

      internal void DoneWith(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception? exception)
      {
         if(tessage.TessageTypeId.Type == typeof(EndpointInformationQuery))
            return; //this is an initial endpoint information request though which the endpoint IDs we use to track tessages is first established.
         if(exception != null)
         {
            _busExceptions.Add(exception);
         }

         //A tessage this process never sent - one the inbox recovery scan reloaded from its own rows after a crash or a stop - is
         //recorded as handled here, so that the sender's next process redelivering it afterwards doesn't count as in flight: the
         //receiver acknowledges that redelivery as a duplicate, and nothing would mark it done.
         var inFlightTessage = _trackedTessages.GetOrAdd(tessage.TessageId,
                                                         () => new InFlightTessage
                                                               {
                                                                  TessageId = tessage.TessageId,
                                                                  TypeName = tessage.TessageTypeId.CanonicalString,
                                                                  Body = tessage.Body
                                                               });
         inFlightTessage.EndpointDeliveryStatus[handlingEndpointId] = true;
         inFlightTessage.LastFailedTries.Remove(handlingEndpointId);
      }

      internal void FailedTry(TransportTessage.InComing tessage, EndpointId handlingEndpointId, Exception exception)
      {
         //A tessage the inbox recovery scan reloaded has no in-flight entry here, as in DoneWith.
         if(_trackedTessages.TryGetValue(tessage.TessageId, out var inFlightTessage))
            inFlightTessage.LastFailedTries[handlingEndpointId] = exception;
      }

      //A tessage the endpoint marked failed in an earlier process has no in-flight entry here, as in DoneWith.
      internal void Retried(TransportTessage.InComing tessage, EndpointId handlingEndpointId) =>
         _trackedTessages.GetOrAdd(tessage.TessageId,
                                   () => new InFlightTessage
                                         {
                                            TessageId = tessage.TessageId,
                                            TypeName = tessage.TessageTypeId.CanonicalString,
                                            Body = tessage.Body
                                         })
                         .EndpointDeliveryStatus[handlingEndpointId] = false;

      internal void DroppedBeforeDelivery(TransportTessage.OutGoing transportTessage, EndpointId remoteEndpointId) =>
         _trackedTessages[transportTessage.TessageId].EndpointDeliveryStatus.Remove(remoteEndpointId);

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

      internal bool NoTessagesInFlight() => _pendingObservationsByWrapperTeventType.Count == 0
                                         && _trackedTessages.Values.SelectMany(it => it.EndpointDeliveryStatus.Values).All(delivered => delivered);

      internal IReadOnlyList<InFlightTessage> GetUndeliveredTessages() =>
         [.._trackedTessages.Values.Where(it => it.EndpointDeliveryStatus.Values.Any(delivered => !delivered))];

      internal IReadOnlyDictionary<string, int> GetPendingObservations() =>
         _pendingObservationsByWrapperTeventType.ToDictionary(it => it.Key.FullName ?? it.Key.Name, it => it.Value);
   }
}
