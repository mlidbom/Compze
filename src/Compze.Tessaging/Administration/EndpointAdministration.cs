using Compze.Tessaging.Administration._private;
using Compze.Tessaging._internal.SqlLayer;

namespace Compze.Tessaging.Administration;

///<summary>Where an endpoint's administration API starts: a tuery of each part of it, for an <see cref="IAdministrationNavigator"/>.<br/>
/// They hold nothing of any endpoint's state, so the same ones navigate every endpoint's administration.</summary>
public static class EndpointAdministration
{
   //review-naming:administration: EndpointAdministration and FailedTessages are names chosen, not decided.

   ///<summary>The first page of the tessages the endpoint's inbox marked failed. Empty on a best-effort endpoint, which has no<br/>
   /// inbox.</summary>
   public static IAdministrationTuery<FailedTessagesPage> FailedTessages { get; } = new FailedTessagesPageLink(FailedTessagesCursor.First);

   ///<summary>The first page of tessages marked failed at or after <paramref name="utc"/>, oldest mark first.</summary>
   public static IAdministrationTuery<FailedTessagesPage> FailedTessagesMarkedSince(DateTime utc) =>
      new FailedTessagesPageLink(FailedTessagesCursor.MarkedSince(utc));
}
