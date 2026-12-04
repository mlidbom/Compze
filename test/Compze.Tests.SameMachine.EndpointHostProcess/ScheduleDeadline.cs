using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

public sealed class ScheduleDeadline(ScheduledDeadline deadline) : Remotable.ExactlyOnce.Tommand
{
   public ScheduledDeadline Deadline { get; } = deadline;
}
