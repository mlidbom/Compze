using Compze.Abstractions;
using Compze.Tessaging;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

public abstract class ReloadTevent(EntityId id) : TaggregateTeventWithIdentity(id), IReloadTevent
{
   public sealed class Begun(EntityId id, TessageId start) : ReloadTevent(id), IReloadTevent.IBegun { public TessageId Start { get; } = start; }
   public sealed class Resumed(EntityId id, TessageId start) : ReloadTevent(id), IReloadTevent.IResumed { public TessageId Start { get; } = start; }
   public sealed class Stopped(EntityId id) : ReloadTevent(id), IReloadTevent.IStopped;
   public sealed class Completed(EntityId id) : ReloadTevent(id), IReloadTevent.ICompleted;
}

public sealed class ReloadTevent<TTevent>(TTevent tevent) : TaggregateTevent<TTevent>(tevent), IReloadTevent<TTevent> where TTevent : IReloadTevent;
