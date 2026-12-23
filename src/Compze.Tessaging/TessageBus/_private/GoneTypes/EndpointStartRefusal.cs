using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus._private.GoneTypes;

///<summary>What an endpoint says as it refuses to start, since types of its pending tessages are gone from its code: which types, and what the<br/>
/// reader can do, in the middle of a deploy that has just failed.</summary>
sealed class EndpointStartRefusal(EndpointConfiguration endpoint, string databaseDescription, IReadOnlyList<PendingTessages.OfGoneTypes> pending)
{
   readonly EndpointConfiguration _endpoint = endpoint;
   readonly string _databaseDescription = databaseDescription;
   readonly IReadOnlyList<PendingTessages.OfGoneTypes> _pending = pending;

   internal string Message =>
      $"""
       The endpoint {_endpoint.Name} ({_endpoint.Id}) can't start: it still has tessages to send, handle or publish whose types its code no longer has, or no longer maps.

       {string.Join($"{Environment.NewLine}{Environment.NewLine}", _pending.Select(it => it.Description))}

       The endpoint has done nothing with them. What you can do:

       - To have them sent, handled and published, go back to the earlier version of the application, which has the types. This version can start once none of them is left. A tessage is sent only while the endpoint it goes to runs.
       - If a type was removed by mistake, put it back, or its type mapping.
       - If nobody needs the tessages any more, delete them with the SQL below, in the database {_databaseDescription}. First stop every process that runs the endpoint, whatever its version: one that runs has the tessages in memory, and may still send or handle them.

       {string.Join(Environment.NewLine, _pending.SelectMany(it => it.DeletionStatements))}
       """.ReplaceLineEndings();
}
