using Compze.Tessaging.Endpoints;
using Compze.Tessaging._private.SystemBX.ThreadingBX;
using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The inbox could not register an exactly-once tessage that arrived for the endpoint, as when its database failed: a<br/>
/// fatal failure (<see cref="FatalFailures"/>), which stops the endpoint. The inner exception is what failed.</summary>
///<remarks>The sender retries every failure its peer answers with, so that one receiver's bug doesn't stop every endpoint that<br/>
/// sends to it. A receiver that answered with this failure and ran on would leave the sender retrying the tessage forever,<br/>
/// and everything it sent after it waiting behind it. Stopping is never worse than a crash, which exactly-once in-order<br/>
/// delivery survives: the sender keeps the tessage, and those after it, and delivers them once the endpoint runs again.</remarks>
class TessageRegistrationFailedException : Exception
{
   internal TessageId TessageId { get; }

   TessageRegistrationFailedException(TessageId tessageId, string message, Exception failure) : base(message, failure) => TessageId = tessageId;

   ///<summary>Saving <paramref name="tessage"/> failed, and its registration, which commits as one with the save, didn't<br/>
   /// happen, or its commit can't be told from the failure.</summary>
   internal static TessageRegistrationFailedException WhileSaving(EndpointConfiguration endpoint, TransportTessage.InComing tessage, Exception failure) =>
      new(tessage.TessageId,
          $"The endpoint {endpoint.Name} could not register the {Describe(tessage)} in its inbox, so it stops. "
        + "The sender retains the tessage, and those it sent after it, and delivers them once the endpoint runs again. "
        + "Remove the cause of the failure, the inner exception, and start the endpoint again.",
          failure);

   ///<summary>The inbox registered <paramref name="tessage"/>, and failed before it had taken its place in the handling order.<br/>
   /// The next start of the endpoint takes it into its place, ahead of what its sender sent after it.</summary>
   internal static TessageRegistrationFailedException AfterSaving(EndpointConfiguration endpoint, TransportTessage.InComing tessage, Exception failure) =>
      new(tessage.TessageId,
          $"The endpoint {endpoint.Name} registered the {Describe(tessage)} in its inbox, and then failed before the tessage had taken its place in the handling order, so it stops. "
        + "Its next start handles the tessage before those its sender sent after it. "
        + "Remove the cause of the failure, the inner exception, and start the endpoint again.",
          failure);

   static string Describe(TransportTessage.InComing tessage) =>
      $"{(tessage.TessageTypeEnum == TransportTessageType.ExactlyOnceTevent ? "exactly-once tevent" : "exactly-once tommand")} {tessage.TessageId} "
    + $"of the type {tessage.TessageTypeId.Type.FullName}, at {tessage.DeliveryStreamPosition}";
}
