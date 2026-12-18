using Compze.Contracts;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The places in the handling order that some of an inbox's tessages have, such as those it executes. It answers whether a<br/>
/// tessage must wait for any of them (<see cref="HoldUp"/>).</summary>
sealed class PlacesInTheHandlingOrder
{
   int _inTheEndpointsOrder;

   ///<summary>Whether a tessage whose place is <paramref name="place"/> must stay in order with a tessage that has one of these<br/>
   /// places, and so waits for it.</summary>
   internal bool HoldUp(PlaceInTheHandlingOrder place) => place.KeepsAPlace && _inTheEndpointsOrder > 0;

   ///<summary>Includes <paramref name="place"/>. Several tessages may have the same place.</summary>
   internal void Include(PlaceInTheHandlingOrder place)
   {
      if(place.KeepsAPlace) _inTheEndpointsOrder++;
   }

   ///<summary>Takes out <paramref name="place"/>, which was included.</summary>
   internal void TakeOut(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return;
      State.Assert(_inTheEndpointsOrder > 0, () => "Took out a place in the endpoint's order that wasn't included.");
      _inTheEndpointsOrder--;
   }
}
