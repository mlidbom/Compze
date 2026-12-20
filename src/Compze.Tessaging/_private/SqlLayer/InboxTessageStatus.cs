namespace Compze.Tessaging._private.SqlLayer;

///<summary>Where an admitted tessage's handling stands. A handled tessage has no status: its row is deleted in the unit of work that<br/>
/// handles it.</summary>
enum InboxTessageStatus
{
   UnHandled = 0,
   Failed = 2
}
