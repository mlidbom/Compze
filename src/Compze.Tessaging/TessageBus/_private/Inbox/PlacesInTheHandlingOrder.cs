namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The places in the handling order that some of an inbox's tessages have: those it executes, or those ahead of a<br/>
/// tessage in its line. It answers whether a tessage must wait for any of them (<see cref="HoldUp"/>).</summary>
sealed class PlacesInTheHandlingOrder
{
   //wip: A prototype, for the design study src/Compze.Tessaging/dev_docs/WIP/handling-in-order-per-key.md: not for main without Magnus's go on the design.
   readonly HashSet<OrderingPartitionId> _orderingPartitions = [];
   int _inTheEndpointsOrder;

   ///<summary>Whether a tessage whose place is <paramref name="place"/> must stay in order with a tessage that has one of these<br/>
   /// places, and so waits for it.</summary>
   internal bool HoldUp(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return false;
      if(_inTheEndpointsOrder > 0) return true;
      return place.OrderingPartition is {} partition ? _orderingPartitions.Contains(partition) : _orderingPartitions.Count > 0;
   }

   ///<summary>Includes <paramref name="place"/>. Several tessages may have the same ordering partition for a place.</summary>
   internal void Include(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return;
      if(place.OrderingPartition is {} partition) _orderingPartitions.Add(partition);
      else _inTheEndpointsOrder++;
   }

   ///<summary>Takes out <paramref name="place"/>, which was included once: the place of an executing tessage, of which no two have<br/>
   /// places that must stay in order with each other.</summary>
   internal void TakeOut(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return;
      if(place.OrderingPartition is {} partition) _orderingPartitions.Remove(partition);
      else _inTheEndpointsOrder--;
   }

   internal void Clear()
   {
      _orderingPartitions.Clear();
      _inTheEndpointsOrder = 0;
   }
}
