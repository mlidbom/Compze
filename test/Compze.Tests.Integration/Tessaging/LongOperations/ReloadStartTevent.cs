using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

public interface IReloadStartTevent : IExactlyOnceTevent
{
   EntityId Reload { get; }
   TessageId Start { get; }
}

public abstract class ReloadStartTevent(EntityId reload, TessageId start) : IReloadStartTevent
{
   public TessageId Id { get; } = TessageId.New();
   public EntityId Reload { get; } = reload;
   public TessageId Start { get; } = start;

   public sealed class Confirmed(EntityId reload, TessageId start, TommandAttemptId receipt) : ReloadStartTevent(reload, start)
   {
      public TommandAttemptId Receipt { get; } = receipt;
   }
   public sealed class Unconfirmed(EntityId reload, TessageId start) : ReloadStartTevent(reload, start);
   public sealed class DeadlineElapsed(EntityId reload, TessageId start) : ReloadStartTevent(reload, start);
}
