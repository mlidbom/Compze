namespace Compze.Tessaging.TessageBus._internal.AtLeastOnce;

///<summary>Where an at-least-once tommand's current attempt stands. Stored by number in its inbox row: never renumber a member.</summary>
enum Phase : short
{
   Started = 0,
   AwaitingPolicy = 1,
   Retry = 2
}
