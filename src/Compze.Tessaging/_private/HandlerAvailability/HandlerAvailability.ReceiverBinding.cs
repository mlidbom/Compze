using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>Binds a tommand to one receiver at send time. Each router update evaluates <see cref="IsSettled"/> again, until<br/>
   /// binding succeeds, the endpoint's stop stops the router, or the handler-availability timeout expires.</summary>
   sealed class ReceiverBinding
   {
      readonly HandlerAvailability _availability;
      readonly Type _tommandType;
      EndpointId? _receiverId;
      IReadOnlyList<EndpointId> _knownHandlerIds = [];
      bool _isRouterStopped;

      internal ReceiverBinding(HandlerAvailability availability, Type tommandType)
      {
         _availability = availability;
         _tommandType = tommandType;
      }

      ///<summary>Whether waiting longer can change nothing: the tommand is bound, or the router has stopped, so that no other receiver<br/>
      /// can be discovered or connect.</summary>
      internal bool IsSettled()
      {
         _isRouterStopped = _availability._router.IsStopped;
         return TryBind() || _isRouterStopped;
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
         throw _isRouterStopped ? CreateEndpointStopException() : CreateTimeoutException();
      }

      Exception CreateEndpointStopException() =>
         _knownHandlerIds.Count == 0
            ? NoHandlerForTessageTypeException.CreateForEndpointStop(_tommandType)
            : MultipleHandlersForTessageTypeException.CreateForEndpointStop(_tommandType, _knownHandlerIds);

      Exception CreateTimeoutException() =>
         _knownHandlerIds.Count == 0
            ? NoHandlerForTessageTypeException.CreateForHandlerAvailabilityTimeout(_tommandType, _availability._timeout.Duration)
            : MultipleHandlersForTessageTypeException.CreateForHandlerAvailabilityTimeout(_tommandType, _availability._timeout.Duration, _knownHandlerIds);
   }
}
