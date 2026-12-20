using Compze.Contracts;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.TessageBus.Exceptions;
using Compze.Tessaging.TessageBus._private.TessageHandling.Dispatching;

namespace Compze.Tessaging._private.HandlerAvailability;

partial class HandlerAvailability
{
   ///<summary>One send's bind of its tommand to a receiver, which <see cref="TryBind"/> tries each time the router's state changes,<br/>
   /// within the endpoint's patience.</summary>
   sealed class BindOfAReceiver
   {
      readonly HandlerAvailability _availability;
      readonly Type _tommandType;
      EndpointId? _bindableReceiverId;
      IReadOnlyList<EndpointId> _rememberedHandlerIds = [];

      internal BindOfAReceiver(HandlerAvailability availability, Type tommandType)
      {
         _availability = availability;
         _tommandType = tommandType;
      }

      ///<summary>Whether a receiver is bindable now, in the preference order the bind always had: the live handler — current by<br/>
      /// definition — over the sole remembered one.</summary>
      internal bool TryBind()
      {
         var liveConnection = _availability._router.LiveConnectionToHandlerFor(_tommandType);
         if(liveConnection != null)
         {
            _bindableReceiverId = liveConnection.EndpointInformation.Id;
            return true;
         }

         _rememberedHandlerIds = _availability._peerRegistry.HandlerIdsFor(_tommandType);
         if(_rememberedHandlerIds.Count != 1) return false;
         _bindableReceiverId = _rememberedHandlerIds[0];
         return true;
      }

      ///<summary>The bound receiver, when <paramref name="aReceiverIsBindable"/>; otherwise the endpoint's patience ran out, and this<br/>
      /// throws why: no handler remembered, or several and none live.</summary>
      internal EndpointId TheReceiverOnceBindable(bool aReceiverIsBindable)
      {
         if(aReceiverIsBindable) return _bindableReceiverId._assert().NotNull();

         throw _rememberedHandlerIds.Count == 0
                  ? NoHandlerForTessageTypeException.CreateForHandlerAvailabilityTimeout(_tommandType, _availability._patience.Duration)
                  : MultipleHandlersForTessageTypeException.CreateForHandlerAvailabilityTimeout(_tommandType, _availability._patience.Duration, _rememberedHandlerIds);
      }
   }
}
