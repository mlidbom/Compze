using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;
using Compze.Tessaging._internal.Transport;
using Compze.Tessaging.Typermedia;
using System.Text;
using System.Transactions;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageTypes;
using Compze.TypeIdentifiers;
using Compze.Tessaging.TessageBus._internal;

namespace Compze.Tessaging.TessageBus._private.Outbox;

// ReSharper disable once ClassCannotBeInstantiated rider is plain confused
partial class Outbox
{
   internal class TessageStorage : ITessageStorage
   {
      // ReSharper disable once MemberHidesStaticFromOuterClass
      internal static void RegisterWith(IComponentRegistrar registrar)
         => registrar.Register(Singleton.For<ITessageStorage>()
                                        .CreatedBy((ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, ITessagingSerializer serializer)
                                                      => new TessageStorage(sqlLayer, typeMap, serializer)));

      readonly ITessagingSqlLayer.IOutboxSqlLayer _sqlLayer;
      readonly ITypeMap _typeMap;
      readonly ITessagingSerializer _serializer;

      TessageStorage(ITessagingSqlLayer.IOutboxSqlLayer sqlLayer, ITypeMap typeMap, ITessagingSerializer serializer)
      {
         _sqlLayer = sqlLayer;
         _typeMap = typeMap;
         _serializer = serializer;
      }

      public async Task<(TransportTessage.OutGoing Saved, IReadOnlyDictionary<EndpointId, long> Sequences)> SaveTessageAsync(ITessage tessage, TessageId dedupId, params EndpointId[] receiverEndpointIds)
      {
         TransportTessage.OutGoing saved;
         try
         {
            saved = TransportTessage.OutGoing.Create(tessage, dedupId, _typeMap, _serializer);
            TransportText.Utf8.GetByteCount(saved.Body);
            TransportText.Utf8.GetByteCount(saved.Type.CanonicalString);
            TransportText.Utf8.GetByteCount(TransportRequest.NameOf(saved.Type.Type));
         }
         catch(EncoderFallbackException cause)
         {
            var failure = new TessageNotExecutedException($"Cannot save tessage {dedupId} ({tessage.GetType().FullName}) to the outbox because its wire representation cannot be encoded as UTF-8.", cause);
            Transaction.Current?.Rollback(failure);
            throw failure;
         }

         var row = new ITessagingSqlLayer.OutboxTessageWithReceivers(saved.Body, saved.Type, dedupId, receiverEndpointIds);
         return (saved, await _sqlLayer.SaveTessageAsync(row).caf());
      }

      public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber) =>
         await _sqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync(receiverId, sequenceNumber).caf();

      public async Task MarkAsReceivedAsync(TessageId tessageId, EndpointId receiverId)
      {
         var result = await _sqlLayer.MarkAsReceivedAsync(tessageId, receiverId).caf();

         if(result == ITessagingSqlLayer.MarkAsReceivedResult.WasAlreadyMarked)
         {
            this.Log().Info($"Tessage {tessageId} to endpoint {receiverId.Value} was already marked as received.");
         }
      }

      public async Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception)
      {
         var failureReason = exception != null
                                ? $"{exception.GetType().Name}: {exception.Message}\n{exception.StackTrace}"
                                : "Unknown failure";

         await _sqlLayer.RecordDeliveryFailureAsync(tessageId, receiverId, failureReason).caf();
      }

      public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId) =>
         await _sqlLayer.GetUndeliveredTessagesForEndpointAsync(endpointId).caf();

      public async Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds) =>
         await _sqlLayer.StrandUndeliveredTessagesAsync(endpointId, tessageIds).caf();

      public async Task StartAsync() => await _sqlLayer.InitAsync().caf();
   }
}
