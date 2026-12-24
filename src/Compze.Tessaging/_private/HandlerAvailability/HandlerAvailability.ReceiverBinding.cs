using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>Binds a tommand to one receiver at send time. Each router update evaluates <see cref="IsSettled"/> again, until<br/>
   /// binding succeeds, the endpoint's stop is requested, or the handler-availability timeout expires.</summary>
   sealed class ReceiverBinding
   {
      readonly HandlerAvailability _availability;
      readonly Type _tommandType;
      EndpointId? _receiverId;
      IReadOnlyList<EndpointId> _knownHandlerIds = [];
      bool _isEndpointStopping;

      internal ReceiverBinding(HandlerAvailability availability, Type tommandType)
      {
         _availability = availability;
         _tommandType = tommandType;
      }

      ///<summary>Whether the wait has ended: the tommand is bound, or the endpoint is stopping, and so waits for no other receiver to be<br/>
      /// discovered or connect.</summary>
      internal bool IsSettled()
      {
         _isEndpointStopping = _availability._router.IsStopRequested;
         return TryBind() || _isEndpointStopping;
      }

      ///<summary>Prefers the connected handler, otherwise binds to the sole known handler.</summary>
      bool TryBind()
      {
         var liveConnection = _availability._router.FindLiveHandlerConnection(_tommandType);
         if(liveConnection != null)
         {
            _receiverId = liveConnection.EndpointInformation.Id;
            return true;
         }

         _knownHandlerIds = _availability._peerRegistry.GetHandlerIds(_tommandType);
         if(_knownHandlerIds.Count != 1) return false;
         _receiverId = _knownHandlerIds[0];
         return true;
      }

      ///<summary>Returns the id of the receiver the tommand is bound to, once the wait for <see cref="IsSettled"/> has ended, or throws an<br/>
      /// exception that says why it could not be bound.</summary>
      internal EndpointId GetReceiverIdOrThrow()
      {
         if(_receiverId != null) return _receiverId;

         //todo: Name the endpoints the registry lists that speak another wire protocol version, as TypermediaRouteWait's
         //   NoHandlerForTypermediaTypeException does from TessagingRouter.ProtocolIncompatibleEndpoints: the receiver may be one
         //   of theirs. HandlerAvailability.AwaitHandlersAsync's EndpointNotReadyException says nothing of versions either.
         var waitEndReason = _availability.GetWaitEndReason(_isEndpointStopping);
         throw _knownHandlerIds.Count == 0
                  ? NoHandlerForTessageTypeException.Create(_tommandType, waitEndReason)
                  : MultipleHandlersForTessageTypeException.Create(_tommandType, _knownHandlerIds, waitEndReason);
      }
   }
}
