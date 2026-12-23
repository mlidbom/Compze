using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.Endpoints;

namespace Compze.Tessaging.TessageBus._private.GoneTypes;

///<summary>The start of an exactly-once endpoint was rejected, since it still has tessages to send, handle or publish whose types are gone from<br/>
/// its code. The message is all that its reader has, in the middle of a deploy that has just failed: which types, how many tessages, for which<br/>
/// receivers, and what can be done.</summary>
sealed partial class PendingTessageTypesGoneException : InvalidOperationException
{
   ///<param name="endpoint">The endpoint whose start was rejected.</param>
   ///<param name="sections">What to say of each kind of tessages that there are.</param>
   ///<param name="databaseDescription">The domain database that the endpoint has joined.</param>
   ///<param name="dialect">How the database's engine writes the SQL.</param>
   internal PendingTessageTypesGoneException(EndpointConfiguration endpoint, IReadOnlyList<Section> sections, string databaseDescription, DeletionSqlDialect dialect)
      : base($"""
              The endpoint {endpoint.Name} ({endpoint.Id}) can't start: it still has tessages to send, handle or publish whose types its code no longer has, or no longer maps.

              {string.Join($"{Environment.NewLine}{Environment.NewLine}", sections.Select(it => it.Text))}

              The endpoint has done nothing with them. What you can do:

              - To have them sent, handled and published, go back to the earlier version of the application, which has the types. If this version took the endpoint over from it, it has stopped: start it again. This version can start once none of the tessages is left. A tessage is sent only while the endpoint it goes to runs.
              - If a type was removed by mistake, put it back, or its type mapping.
              - If nobody needs the tessages any more, delete them with the SQL below, in the database {databaseDescription}. First stop every process that runs the endpoint, whatever its version: one that runs has the tessages in memory, and may still send or handle them.

              {string.Join(Environment.NewLine, dialect.SessionSettings.Concat(sections.SelectMany(it => it.DeletionStatements)))}
              """.ReplaceLineEndings()) {}
}
