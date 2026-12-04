using Compze.Tessaging;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.Tessaging.LongOperations;

public interface IReloadTevent : ITaggregateTeventWithIdentity
{
   public interface IAwaitingStart : IReloadTevent { TessageId Start { get; } }
   public interface IBegun : IAwaitingStart, ITaggregateCreatedTevent;
   public interface IResumed : IAwaitingStart;
   public interface IStopped : IReloadTevent;
   public interface ICompleted : IReloadTevent;
}

public interface IReloadTevent<out TTevent> : ITaggregateTevent<TTevent> where TTevent : IReloadTevent;
