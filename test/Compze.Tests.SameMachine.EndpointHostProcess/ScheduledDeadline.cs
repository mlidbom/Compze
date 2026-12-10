using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

///<summary>A deadline the specification schedules through the endpoint host process.</summary>
public interface IDeadlineTevent : IExactlyOnceTevent
{
   ///<summary>The deadline was reached: the scheduled publication of it happened.</summary>
   interface Elapsed : IDeadlineTevent;
}

public sealed class ScheduledDeadline : IDeadlineTevent.Elapsed
{
   public TessageId Id { get; private set; } = TessageId.New();
   public string PublicationGateName => $"Compze-scheduled-publication-{Id}";
}
