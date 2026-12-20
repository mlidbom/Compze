using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.TessageBus.AtLeastOnce;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

///<summary>What became of the <see cref="StartReloadTommand"/> a <see cref="LongOperations.Reload"/> sent outside: each tevent names the<br/>
/// reload and the start.</summary>
public interface IReloadStartTevent : IExactlyOnceTevent
{
   EntityId Reload { get; }
   TessageId Start { get; }

   ///<summary>The outside host confirmed the start, with the receipt of the attempt it accepted.</summary>
   interface Confirmed : IReloadStartTevent { TommandHandlingAttemptId Receipt { get; } }
   ///<summary>The start's handler gave up without the outside host's confirmation.</summary>
   interface Unconfirmed : IReloadStartTevent;
   ///<summary>The deadline the reload scheduled for the start elapsed.</summary>
   interface DeadlineElapsed : IReloadStartTevent;
}

public abstract class ReloadStartTevent(EntityId reload, TessageId start) : IReloadStartTevent
{
   public TessageId Id { get; } = TessageId.New();
   public EntityId Reload { get; } = reload;
   public TessageId Start { get; } = start;

   public sealed class Confirmed(EntityId reload, TessageId start, TommandHandlingAttemptId receipt) : ReloadStartTevent(reload, start), IReloadStartTevent.Confirmed
   {
      public TommandHandlingAttemptId Receipt { get; } = receipt;
   }
   public sealed class Unconfirmed(EntityId reload, TessageId start) : ReloadStartTevent(reload, start), IReloadStartTevent.Unconfirmed;
   public sealed class DeadlineElapsed(EntityId reload, TessageId start) : ReloadStartTevent(reload, start), IReloadStartTevent.DeadlineElapsed;
}
