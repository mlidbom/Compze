using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

public sealed class StartReloadTommand(EntityId reload) : IAtLeastOnceTommand
{
   public TessageId Id { get; } = TessageId.New();
   public EntityId Reload { get; } = reload;
}
