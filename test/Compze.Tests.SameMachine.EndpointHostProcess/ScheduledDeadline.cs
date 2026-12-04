using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

public interface IScheduledDeadline : IExactlyOnceTevent;

public sealed class ScheduledDeadline : IScheduledDeadline
{
   public TessageId Id { get; private set; } = TessageId.New();
   public string PublicationGateName => $"Compze-scheduled-publication-{Id}";
}
