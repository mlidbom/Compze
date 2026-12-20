using Compze.Tessaging._private.Transport;

namespace Compze.Tessaging.TessageBus._private.Inbox;

///<summary>The inbox refused an arriving exactly-once tessage because registering an earlier one failed, which stops the<br/>
/// endpoint: see <see cref="TessageRegistrationFailedException"/>. The sender keeps the tessage, and delivers it once the<br/>
/// endpoint runs again.</summary>
class TessageRefusedAfterAFailedRegistrationException : TessageRefusedByTheInboxException
{
   internal TessageRefusedAfterAFailedRegistrationException(TransportTessage.InComing tessage, TessageRegistrationFailedException failedRegistration)
      : base($"The inbox rejected tessage {tessage.TessageId}: it registers nothing more, since registering tessage {failedRegistration.TessageId} failed, and the endpoint is stopping. "
           + "The sender retains the tessage, and delivers it once the endpoint runs again.",
             failedRegistration) {}
}
