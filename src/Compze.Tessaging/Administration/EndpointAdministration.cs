using Compze.Abstractions;
using Compze.Tessaging.Administration._private;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tessaging.Administration;

///<summary>Where an endpoint's administration API starts: a tuery of each part of it, for an <see cref="IAdministrationNavigator"/>.<br/>
/// They hold nothing of any endpoint's state, so the same ones navigate every endpoint's administration.</summary>
public static class EndpointAdministration
{
   //review-naming:administration: EndpointAdministration and FailedTessages are names chosen, not decided.

   ///<summary>The first page of the tessages the endpoint's inbox marked failed. Empty on a best-effort endpoint, which has no<br/>
   /// inbox.</summary>
   public static IAdministrationTuery<FailedTessagesPage> FailedTessages { get; } = new ListFailedTessagesTuery(FailedTessagesCursor.First);

   ///<summary>The first page of tessages marked failed at or after <paramref name="time"/>, oldest mark first.</summary>
   ///<remarks>The inbox timestamps a mark before its transaction commits. Polling from the last mark seen can miss a mark<br/>
   /// with an earlier timestamp that commits later. Observe <see cref="ITessageMarkedFailed"/> and recover from<br/>
   /// <see cref="IAdministrationTeventsDropped.EarliestDroppedAt"/> when notified of a drop.</remarks>
   public static IAdministrationTuery<FailedTessagesPage> FailedTessagesMarkedSince(DateTimeOffset time) =>
      new ListFailedTessagesTuery(FailedTessagesCursor.MarkedSince(time.UtcDateTime));

   ///<summary>The first page of failed tessages assignable to <typeparamref name="TTessage"/>, marked at or after<br/>
   /// <paramref name="markedSince"/> when supplied. Each is deserialized by the endpoint. For a tevent the filter applies to the wrapped tevent.</summary>
   ///<remarks>Mark times precede commit. Polling from the last mark seen can skip an earlier timestamp that commits later.<br/>
   /// Observe <see cref="ITessageMarkedFailed{TTessage}"/> and use <see cref="IAdministrationTeventsDropped.EarliestDroppedAt"/> to recover missed marks.</remarks>
   ///<remarks>While this endpoint does not own its inbox, each typed page refreshes its type catalog to include failures marked by the running owner.<br/>
   /// If a matching tessage cannot be deserialized, reading its page fails. <see cref="FailedTessages"/> still provides its stored body and retry tommand.<br/>
   /// A tessage whose type has gone from the endpoint's code since it was marked failed matches no type, and is only in untyped reads such as <see cref="FailedTessages"/>.</remarks>
   public static IAdministrationTuery<FailedTessagesPage<TTessage>> FailedTessagesOf<TTessage>(DateTimeOffset? markedSince = null) where TTessage : ITessage =>
      new ListFailedTessagesTuery<TTessage>(markedSince is {} time ? FailedTessagesCursor.MarkedSince(time.UtcDateTime) : FailedTessagesCursor.First);

   ///<summary>The tessage with <paramref name="id"/> if it is currently marked failed.</summary>
   public static IAdministrationTuery<Option<FailedTessageResource>> FailedTessageWithId(TessageId id) => new TryGetFailedTessageTuery(id);

   ///<summary>The tessage with <paramref name="id"/>, deserialized, if it is currently marked failed and is assignable to<br/>
   /// <typeparamref name="TTessage"/>. As with <see cref="FailedTessagesOf{TTessage}"/>, a publisher's tevent is unwrapped.</summary>
   public static IAdministrationTuery<Option<FailedTessageResource<TTessage>>> FailedTessageWithId<TTessage>(TessageId id) where TTessage : ITessage =>
      new TryGetFailedTessageTuery<TTessage>(id);
}
