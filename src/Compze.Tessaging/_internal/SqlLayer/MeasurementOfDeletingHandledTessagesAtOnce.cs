namespace Compze.Tessaging._internal.SqlLayer;

///<summary>Measurement scaffolding, never to reach main: whether the inbox deletes a handled tessage's row, in the unit of work that<br/>
/// handles it, instead of marking it succeeded. Read from the environment variable<br/>
/// <c>COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE</c>, so that one build measures both.</summary>
static class MeasurementOfDeletingHandledTessagesAtOnce
{
   //wip: The measurements of topic d7ece0419d194b98b7900496cd760cec. Revert this, and its uses in the three inbox SQL layers, once
   //   they are done.
   internal static bool InboxDeletesAtOnce { get; } = Environment.GetEnvironmentVariable("COMPZE_MEASUREMENT_INBOX_DELETES_AT_ONCE") == "true";
}
