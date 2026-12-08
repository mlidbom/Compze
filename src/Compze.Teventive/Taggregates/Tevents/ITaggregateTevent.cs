using Compze.Abstractions;
using Compze.Tessaging.TessageTypes;

namespace Compze.Teventive.Taggregates.Tevents;

public interface ITaggregateTevent<out TTeventInterface> : IPublisherTevent<TTeventInterface>
   where TTeventInterface : ITaggregateTevent;

///<summary>A tevent a taggregate publishes: it carries the taggregate's id, the version the tevent gave it, and when it was published.</summary>
///<remarks>It declares no delivery guarantee and no identity of its own, so it is published and handled synchronously within the process.<br/>
/// A hierarchy that a tevent store keeps declares <see cref="ITaggregateTeventWithIdentity"/>, and one that is delivered to other<br/>
/// processes declares its guarantee, such as <see cref="IExactlyOnceTevent"/>.</remarks>
public interface ITaggregateTevent : ITevent
{
   bool ITevent.RequiresImmediatePublication => true;

   ///<summary>The version this tevent gave its taggregate: see <see cref="ITaggregate.Version"/>.</summary>
   ///<remarks>In a tevent store's history it counts the taggregate's tevents, so with <see cref="TaggregateId"/> it is unique. A taggregate<br/>
   /// that a memory image state store keeps counts from 1 again at each load, so across loads two of its tevents can carry the same.</remarks>
   int TaggregateVersion { get; }
   EntityId TaggregateId { get; }
   ///<summary>When the taggregate published this tevent, at offset zero, by the clock of the container that built the taggregate, in<br/>
   /// whole microseconds: the precision every database a tevent store keeps tevents in stores. It is set when the tevent is published,<br/>
   /// before any applier runs, so an applier may read it.</summary>
   DateTimeOffset UtcTimeStamp { get; }
}