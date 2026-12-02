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
   public static IAdministrationTuery<FailedTessagesPage> FailedTessages { get; } = new FailedTessagesPageLink(FailedTessagesCursor.First);

   ///<summary>The first page of tessages marked failed at or after <paramref name="utc"/>, oldest mark first.</summary>
   ///<remarks>The inbox timestamps a mark before its transaction commits. Polling from the last mark seen can miss a mark<br/>
   /// with an earlier timestamp that commits later. Observe <see cref="ITessageMarkedFailed"/> and recover from<br/>
   /// <see cref="IAdministrationTeventsMayHaveBeenMissed.ReadFailedTessagesFromUtc"/> when told of a drop.</remarks>
   public static IAdministrationTuery<FailedTessagesPage> FailedTessagesMarkedSince(DateTime utc) =>
      new FailedTessagesPageLink(FailedTessagesCursor.MarkedSince(utc));

   ///<summary>The first page of failed tessages assignable to <typeparamref name="TTessage"/>, marked at or after<br/>
   /// <paramref name="markedSinceUtc"/> when supplied. Each is deserialized by the endpoint. For a tevent the filter applies to the wrapped tevent.</summary>
   ///<remarks>Mark times precede commit. Polling from the last mark seen can skip an earlier timestamp that commits later.<br/>
   /// Observe <see cref="ITessageMarkedFailed{TTessage}"/> and use <see cref="IAdministrationTeventsMayHaveBeenMissed.ReadFailedTessagesFromUtc"/> to recover missed marks.</remarks>
   ///<remarks>While this endpoint does not own its inbox, each typed page refreshes its type catalog to include failures marked by the running owner.<br/>
   /// If a matching tessage cannot be deserialized, reading its page fails. <see cref="FailedTessages"/> still provides its stored body and retry tommand.</remarks>
   public static IAdministrationTuery<FailedTessagesPage<TTessage>> FailedTessagesOf<TTessage>(DateTime? markedSinceUtc = null) where TTessage : ITessage =>
      new FailedTessagesPageLink<TTessage>(markedSinceUtc is {} utc ? FailedTessagesCursor.MarkedSince(utc) : FailedTessagesCursor.First);

   ///<summary>The tessage with <paramref name="id"/> if it is currently marked failed.</summary>
   public static IAdministrationTuery<Option<FailedTessage>> FailedTessageWithId(TessageId id) => new FailedTessageById(id);

   ///<summary>The tessage with <paramref name="id"/>, deserialized, if it is currently marked failed and is assignable to<br/>
   /// <typeparamref name="TTessage"/>. As with <see cref="FailedTessagesOf{TTessage}"/>, a publisher's tevent is unwrapped.</summary>
   public static IAdministrationTuery<Option<FailedTessage<TTessage>>> FailedTessageWithId<TTessage>(TessageId id) where TTessage : ITessage =>
      new FailedTessageById<TTessage>(id);
}
