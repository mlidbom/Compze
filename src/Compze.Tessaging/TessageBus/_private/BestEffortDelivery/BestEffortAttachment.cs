using System.Threading.Channels;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Internals.SystemBX.ThreadingBX.TasksBX;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Peers;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Threading.Tasks;
using Compze.TypeIdentifiers;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>The control exchanges of one installed route. Its notice numbers and its cancellation belong to this
/// attachment, so a response to a retired attachment can only complete that attachment's work.</summary>
sealed class BestEffortAttachment
{
   readonly EndpointInstance _local;
   readonly SubscriptionNotificationRetry _retry;
   readonly SubscriptionNotificationHandlers _handlers;
   readonly EndpointInformation _peer;
   readonly KnownPeer? _subscriptions;
   readonly EndpointAddress _address;
   readonly IEndpointInformationQueryTransport _transport;
   readonly CancellationToken _stopping;
   readonly long _attachment;
   readonly Channel<bool>? _notices;
   long _requested;
   int _requiresRediscovery;

   internal BestEffortAttachment(EndpointInstance local, SubscriptionNotificationHandlers handlers, EndpointInformation peer, ITypeMap typeMap, EndpointAddress address,
                                 IEndpointInformationQueryTransport transport, long attachment, SubscriptionNotificationRetry retry, CancellationToken stopping)
   {
      _local = local;
      _retry = retry;
      _handlers = handlers;
      _peer = peer;
      _address = address;
      _transport = transport;
      _stopping = stopping;
      _attachment = attachment;
      if(attachment == 0) return;
      _subscriptions = new KnownPeer(peer.Id, peer.HandledTessageTypes, typeMap);
      _notices = Channel.CreateBounded<bool>(1);
   }

   internal Task Stopped { get; private set; } = Task.CompletedTask;
   internal bool ConsumeRediscoveryRequest() => Interlocked.Exchange(ref _requiresRediscovery, 0) != 0;

   internal bool ConfirmSubscriber(Guid instance)
   {
      if(instance == _peer.SubscriptionNotifications?.InstanceId) return _notices != null;
      Interlocked.Exchange(ref _requiresRediscovery, 1);
      return false;
   }

   internal bool HasMatchingSubscriptionSince(long number, Type wrapperType) => _attachment > number && _subscriptions!.SubscribesToTeventsOf(wrapperType);

   internal void Start(ITaskRunner tasks)
   {
      if(_peer.SubscriptionNotifications is not {} support) return;
      var sending = Task.CompletedTask;
      var confirming = Task.CompletedTask;
      if(_notices != null)
      {
         NotifyDeliveryStartedOrResumed();
         sending = tasks.RunAsync($"Notify subscriber {_peer.Id}", () => SendNoticesAsync(support));
      }
      if(_handlers.HasHandlersFor(_peer.Id) && !_handlers.HasConfirmationFrom(_peer.Id, support.InstanceId))
         confirming = tasks.RunAsync($"Confirm subscription with publisher {_peer.Id}", () => ConfirmSubscriberAsync(support));
      Stopped = Task.WhenAll(sending, confirming);
   }

   internal void NotifyDeliveryStartedOrResumed()
   {
      if(_notices == null) return;
      Interlocked.Increment(ref _requested);
      _notices.Writer.TryWrite(true);
   }

   async Task SendNoticesAsync(SubscriptionNotificationSupport support)
   {
      try
      {
         long acknowledged = 0;
         var failures = 0;
         while(await _notices!.Reader.WaitToReadAsync(_stopping).caf())
         {
            _stopping.ThrowIfCancellationRequested();
            _notices.Reader.TryRead(out _);
            while(Volatile.Read(ref _requested) != acknowledged)
            {
               _stopping.ThrowIfCancellationRequested();
               var sending = Volatile.Read(ref _requested);
               var notice = new DeliveryStartedOrResumedNotice(_local.Endpoint, _local.Id, support.InstanceId, _attachment, sending);
               if(await _retry.TryExchangeAsync(_transport, _address, notice, _stopping).caf())
               {
                  acknowledged = sending;
                  failures = 0;
               }
               else await _retry.DelayAsync(failures++, _stopping).caf();
            }
         }
      }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
   }

   async Task ConfirmSubscriberAsync(SubscriptionNotificationSupport support)
   {
      var request = new SubscriberConfirmationRequest(_local.Endpoint, _local.Id, support.InstanceId);
      try
      {
         for(var failures = 0; !_handlers.HasConfirmationFrom(_peer.Id, support.InstanceId); failures++)
         {
            if(await _retry.TryExchangeAsync(_transport, _address, request, _stopping).caf()) return;
            await _retry.DelayAsync(failures, _stopping).caf();
         }
      }
      catch(OperationCanceledException) when(_stopping.IsCancellationRequested) {}
   }
}
