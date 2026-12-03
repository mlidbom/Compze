using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Logging;
using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.Transport;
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

      public (TransportTessage.OutGoing Saved, IReadOnlyDictionary<EndpointId, long> Sequences) SaveTessage(ITessage tessage, TessageId dedupId, EndpointId[] receiverEndpointIds)
      {
         var saved = TheWireRepresentationOf(tessage, dedupId);
         using var save = new TransactionScope();
         var sequences = _sqlLayer.SaveTessage(new ITessagingSqlLayer.OutboxTessageWithReceivers(saved.Body, saved.Type, dedupId, receiverEndpointIds));
         save.Complete();
         return (saved, sequences);
      }

      public async Task<(TransportTessage.OutGoing Saved, IReadOnlyDictionary<EndpointId, long> Sequences)> SaveTessageAsync(ITessage tessage, TessageId dedupId, EndpointId[] receiverEndpointIds, CancellationToken cancellationToken)
      {
         var saved = TheWireRepresentationOf(tessage, dedupId);
         using var save = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled);
         var sequences = await _sqlLayer.SaveTessageAsync(new ITessagingSqlLayer.OutboxTessageWithReceivers(saved.Body, saved.Type, dedupId, receiverEndpointIds), cancellationToken).caf();
         cancellationToken.ThrowIfCancellationRequested();
         save.Complete();
         return (saved, sequences);
      }

      ///<summary>The tessage as the outbox saves it and the wire carries it: when it can't be encoded as UTF-8, the caller's<br/>
      /// transaction is rolled back with the failure, which is thrown.</summary>
      TransportTessage.OutGoing TheWireRepresentationOf(ITessage tessage, TessageId dedupId)
      {
         try
         {
            return TransportTessage.OutGoing.Create(tessage, dedupId, _typeMap, _serializer);
         }
         catch(EncoderFallbackException cause)
         {
            var failure = new InvalidDataException($"Cannot save tessage {dedupId} ({tessage.GetType().FullName}) to the outbox because its wire representation cannot be encoded as UTF-8.", cause);
            Transaction.Current?.Rollback(failure);
            throw failure;
         }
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
