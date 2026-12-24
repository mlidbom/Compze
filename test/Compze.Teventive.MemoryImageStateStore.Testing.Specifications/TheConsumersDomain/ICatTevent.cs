using Compze.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.MemoryImageStateStore.Testing.Specifications.TheConsumersDomain;

#pragma warning disable CA1812 //Built by the consumer's application, never by the specifications.

interface ICatTevent<out T> : ITaggregateTevent<T> where T : ICatTevent;

interface ICatTevent : ITaggregateTeventWithIdentity
{
   interface Born : ICatTevent, ITaggregateCreatedTevent;
}

class CatTevent<T>(T tevent) : TaggregateTevent<T>(tevent), ICatTevent<T> where T : ICatTevent;

abstract class CatTevent : TaggregateTeventWithIdentity, ICatTevent
{
   protected CatTevent(EntityId taggregateId) : base(taggregateId) {}

   internal sealed class Born(EntityId cat) : CatTevent(cat), ICatTevent.Born;
}
