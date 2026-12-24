using Compze.Tessaging.TessageTypes;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Tests.Integration.CQRS.TaggregateStores.Orders;

public interface IOrderTevent : ITaggregateTeventWithIdentity, IExactlyOnceTevent
{
   public interface IPlaced : IOrderTevent, ITaggregateCreatedTevent;
}

public interface IOrderTevent<out TTevent> : ITaggregateTevent<TTevent> where TTevent : IOrderTevent;
