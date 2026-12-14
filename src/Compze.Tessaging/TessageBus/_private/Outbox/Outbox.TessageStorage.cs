using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.TransactionsCE;
using Compze.Threading.Tasks;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;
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

      public TransportTessage.OutGoing TheWireRepresentationOf(ITessage tessage, TessageId dedupId) =>
         TransportTessage.OutGoing.Create(tessage, dedupId, _typeMap, _serializer);

      public IReadOnlyDictionary<EndpointId, long> SaveTessage(TransportTessage.OutGoing tessage, IReadOnlyList<EndpointId> receiverEndpointIds)
      {
         using var save = new TransactionScope();
         var sequences = _sqlLayer.SaveTessage(new ITessagingSqlLayer.OutboxTessageWithReceivers(tessage.Body, tessage.Type, tessage.TessageId, receiverEndpointIds));
         save.Complete();
         return sequences;
      }

      public async Task<long> GetDeliveryStreamPredecessorSequenceNumberAsync(EndpointId receiverId, long sequenceNumber, CancellationToken cancellationToken) =>
         await _sqlLayer.GetDeliveryStreamPredecessorSequenceNumberAsync(receiverId, sequenceNumber, cancellationToken).caf();

      public async Task MarkAsReceivedAsync(TessageId tessageId, EndpointId receiverId)
      {
         var result = await _sqlLayer.MarkAsReceivedAsync(tessageId, receiverId).caf();

         if(result == ITessagingSqlLayer.MarkAsReceivedResult.WasAlreadyMarked)
         {
            this.Log().Info($"Tessage {tessageId} to endpoint {receiverId.Value} was already marked as received.");
         }
      }

      public async Task MarkAsReceivedAsync(IReadOnlyList<TessageId> tessageIds, EndpointId receiverId)
      {
         if(tessageIds.Count == 1)
         {
            await MarkAsReceivedAsync(tessageIds[0], receiverId).caf();
            return;
         }

         await TransactionScopeCe.ExecuteAsync(async () =>
         {
            foreach(var tessageId in tessageIds) await MarkAsReceivedAsync(tessageId, receiverId).caf();
         }).caf();
      }

      public async Task RecordDeliveryFailureAsync(TessageId tessageId, EndpointId receiverId, Exception? exception, CancellationToken cancellationToken)
      {
         var failureReason = exception != null
                                ? $"{exception.GetType().Name}: {exception.Message}\n{exception.StackTrace}"
                                : "Unknown failure";

         await _sqlLayer.RecordDeliveryFailureAsync(tessageId, receiverId, failureReason, cancellationToken).caf();
      }

      public async Task<IReadOnlyList<ITessagingSqlLayer.UndeliveredTessage>> GetUndeliveredTessagesForEndpointAsync(EndpointId endpointId, CancellationToken cancellationToken) =>
         await _sqlLayer.GetUndeliveredTessagesForEndpointAsync(endpointId, cancellationToken).caf();

      public async Task StrandUndeliveredTessagesAsync(EndpointId endpointId, IReadOnlyList<TessageId> tessageIds, CancellationToken cancellationToken) =>
         await _sqlLayer.StrandUndeliveredTessagesAsync(endpointId, tessageIds, cancellationToken).caf();

      public async Task StartAsync() => await _sqlLayer.InitAsync().caf();
   }
}
