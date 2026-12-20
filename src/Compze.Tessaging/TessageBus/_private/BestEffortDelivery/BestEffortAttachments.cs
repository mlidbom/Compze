using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints._private;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._private.Transport.Advertisement;
using Compze.Threading;
using Compze.TypeIdentifiers;
using Compze.Tessaging._private.SystemBX.ThreadingBX;

namespace Compze.Tessaging.TessageBus._private.BestEffortDelivery;

///<summary>The installed best-effort delivery attachments of this publisher instance. The attachment number lets a
/// committed publish detect subscriptions installed since it selected its queues.</summary>
sealed class BestEffortAttachments(EndpointInstance instance, SubscriptionNotificationHandlers handlers, ITypeMap typeMap, SubscriptionNotificationRetry retry)
{
   readonly EndpointInstance _instance = instance;
   readonly SubscriptionNotificationHandlers _handlers = handlers;
   readonly ITypeMap _typeMap = typeMap;
   readonly SubscriptionNotificationRetry _retry = retry;
   readonly IMonitor _monitor = IMonitor.New();
   readonly Dictionary<EndpointId, BestEffortAttachment> _attached = [];
   long _number;
   internal long Number => Volatile.Read(ref _number);

   internal BestEffortAttachment Attach(EndpointInformation peer, EndpointAddress address, IEndpointInformationQueryTransport transport, ITaskRunner tasks, CancellationToken stopping) =>
      _monitor.Locked(() =>
      {
         var interested = peer.SubscriptionNotifications?.PublishersOfInterest.Contains(_instance.Endpoint) == true;
         var number = interested ? _number + 1 : 0;
         var attachment = new BestEffortAttachment(_instance, _handlers, peer, _typeMap, address, transport, number, _retry, stopping);
         _attached.Add(peer.Id, attachment);
         if(interested) Volatile.Write(ref _number, number);
         attachment.Start(tasks);
         return attachment;
      });

   internal void Detach(EndpointId peer) => _monitor.Locked(() => _attached.Remove(peer));

   internal void CheckNewSubscribersOnCommit(long publicationAttachmentNumber, Type wrapperType)
   {
      if(publicationAttachmentNumber == Number) return;
      _monitor.Locked(() =>
      {
         foreach(var attachment in _attached.Values)
            if(attachment.HasMatchingSubscriptionSince(publicationAttachmentNumber, wrapperType)) attachment.NotifyDeliveryStartedOrResumed();
      });
   }

   internal SubscriptionAcknowledgement Confirm(SubscriberConfirmationRequest request) => _monitor.Locked(() =>
      new SubscriptionAcknowledgement(request.PublisherInstance == _instance.Id && _attached.TryGetValue(request.Subscriber, out var attachment)
                               && attachment.ConfirmSubscriber(request.SubscriberInstance)));
}
