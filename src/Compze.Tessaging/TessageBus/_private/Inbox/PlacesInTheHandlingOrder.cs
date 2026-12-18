using Compze.Contracts;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The places in the handling order that some of an inbox's tessages have, such as those it executes. It answers whether a<br/>
/// tessage must wait for any of them (<see cref="HoldUp"/>).</summary>
sealed class PlacesInTheHandlingOrder
{
   ///<summary>How many of the places are in each ordering partition.</summary>
   readonly Dictionary<OrderingPartitionId, int> _inOrderingPartitions = [];
   int _inTheEndpointsOrder;

   ///<summary>Whether a tessage whose place is <paramref name="place"/> must stay in order with a tessage that has one of these<br/>
   /// places, and so waits for it (<see cref="PlaceInTheHandlingOrder.MustStayInOrderWith"/>).</summary>
   internal bool HoldUp(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return false;
      if(_inTheEndpointsOrder > 0) return true;
      return place.OrderingPartition is {} partition ? _inOrderingPartitions.ContainsKey(partition) : _inOrderingPartitions.Count > 0;
   }

   ///<summary>Includes <paramref name="place"/>. Several tessages may have the same place.</summary>
   internal void Include(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return;
      if(place.OrderingPartition is {} partition) _inOrderingPartitions[partition] = _inOrderingPartitions.GetValueOrDefault(partition) + 1;
      else _inTheEndpointsOrder++;
   }

   ///<summary>Takes out <paramref name="place"/>, which was included.</summary>
   internal void TakeOut(PlaceInTheHandlingOrder place)
   {
      if(!place.KeepsAPlace) return;
      if(place.OrderingPartition is {} partition)
      {
         State.Assert(_inOrderingPartitions.TryGetValue(partition, out var count), $"Took out a place in ordering partition {partition} that wasn't included.");
         if(count == 1) _inOrderingPartitions.Remove(partition);
         else _inOrderingPartitions[partition] = count - 1;
         return;
      }

      State.Assert(_inTheEndpointsOrder > 0, () => "Took out a place in the endpoint's order that wasn't included.");
      _inTheEndpointsOrder--;
   }
}
