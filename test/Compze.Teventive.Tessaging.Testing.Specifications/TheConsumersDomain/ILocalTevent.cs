using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.Tessaging.Testing.Specifications.TheConsumersDomain;

///<summary>The tevents of a taggregate that publishes only within the process, so that no endpoint stores them.</summary>
interface ILocalTevent : ITaggregateTevent
{
   interface Happened : ILocalTevent;
}

abstract class LocalTevent : TaggregateTevent, ILocalTevent
{
   internal sealed class Happened : LocalTevent, ILocalTevent.Happened;
}
