using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.SameMachine.EndpointHostProcess;

public sealed class ExternalStepInTheHostProcess : IAtLeastOnceTommand
{
   public TessageId Id { get; } = TessageId.New();
   public string ReceiptPipe => $"Compze-external-step-{Id}";
}
