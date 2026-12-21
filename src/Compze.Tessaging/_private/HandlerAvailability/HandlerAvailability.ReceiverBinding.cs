using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>Binds a tommand to one receiver at send time. Each router update triggers another<br/>
   /// <see cref="TryBind"/> until binding succeeds or the handler-availability timeout expires.</summary>
   sealed class ReceiverBinding
   {
      readonly HandlerAvailability _availability;
      readonly Type _tommandType;
      EndpointId? _bindableReceiverId;
      IReadOnlyList<EndpointId> _knownHandlerIds = [];

      internal ReceiverBinding(HandlerAvailability availability, Type tommandType)
      {
         _availability = availability;
         _tommandType = tommandType;
      }

      ///<summary>Prefers the connected handler, otherwise binds to the sole known handler.</summary>
      internal bool TryBind()
      {
         var liveConnection = _availability._router.FindLiveHandlerConnection(_tommandType);
         if(liveConnection != null)
         {
            _bindableReceiverId = liveConnection.EndpointInformation.Id;
            return true;
         }

         _knownHandlerIds = _availability._peerRegistry.GetHandlerIds(_tommandType);
         if(_knownHandlerIds.Count != 1) return false;
         _bindableReceiverId = _knownHandlerIds[0];
         return true;
      }

      ///<summary>Returns the bound receiver id or reports why binding timed out.</summary>
      internal EndpointId GetBoundReceiverId(bool isReceiverBindable)
      {
         if(isReceiverBindable) return _bindableReceiverId._assert().NotNull();

         //todo: Name the endpoints the registry lists that speak another wire protocol version, as TypermediaRouteWait's
         //   NoHandlerForTypermediaTypeException does from TessagingRouter.ProtocolIncompatibleEndpoints: the receiver may be one
         //   of theirs. HandlerAvailability.AwaitHandlersAsync's EndpointNotReadyException says nothing of versions either.
         throw _knownHandlerIds.Count == 0
                  ? NoHandlerForTessageTypeException.CreateForHandlerAvailabilityTimeout(_tommandType, _availability._timeout.Duration)
                  : MultipleHandlersForTessageTypeException.CreateForHandlerAvailabilityTimeout(_tommandType, _availability._timeout.Duration, _knownHandlerIds);
      }
   }
}
