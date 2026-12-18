namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The place a tessage has in the order an exactly-once endpoint's inbox handles tessages in: none, for one whose handlers<br/>
/// gave it up (<see cref="HandlingOrder.None"/>), or its place in the endpoint's order, among every tessage that keeps a place.</summary>
///<remarks>Two tessages must stay in order with each other when each keeps a place (<see cref="MustStayInOrderWith"/>). The inbox<br/>
/// handles such tessages one at a time, in the order they took their places in its line, and all others at the same time.</remarks>
sealed class PlaceInTheHandlingOrder
{
   internal static readonly PlaceInTheHandlingOrder None = new(keepsAPlace: false);
   internal static readonly PlaceInTheHandlingOrder InTheEndpointsOrder = new(keepsAPlace: true);

   PlaceInTheHandlingOrder(bool keepsAPlace) => KeepsAPlace = keepsAPlace;

   internal bool KeepsAPlace { get; }

   internal bool MustStayInOrderWith(PlaceInTheHandlingOrder other) => KeepsAPlace && other.KeepsAPlace;
}
