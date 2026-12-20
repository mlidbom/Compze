using Compze.Abstractions;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive;

public interface ITaggregate : ITentity
{
   ///<summary>How many changes the taggregate has been through: at least 1 once it exists, and one more for each tevent it publishes.</summary>
   ///<remarks>What it counts from depends on the store that persists the taggregate. A tevent store rebuilds a taggregate from its whole<br/>
   /// history, so the version counts every tevent the taggregate has ever published. A memory image state store persists a taggregate's<br/>
   /// state, not its history, and restores it at version 1 each time it loads it: the version counts the changes since that load, and<br/>
   /// two of the taggregate's tevents over its life can carry the same <see cref="ITaggregateTevent.TaggregateVersion"/>.</remarks>
   int Version { get; }

   ///<summary>Rebuilds this taggregate's state by applying its persisted history: the wrapped tevents exactly as the store loaded them.<br/>
   /// The stored wrapper is what gets applied - after a migration has rewritten history, the stored wrapper is the truth, not what this taggregate would wrap today.</summary>
   void LoadFromHistory(IEnumerable<ITaggregateTevent<ITaggregateTevent>> history);
   ///<summary>Every tevent this taggregate publishes, as published: inside its publisher's <see cref="ITaggregateTevent{TTeventInterface}"/> wrapper.</summary>
   IObservable<ITaggregateTevent<ITaggregateTevent>> TeventStream { get; }
}

public interface ITaggregate<out TTevent> : ITaggregate where TTevent : ITaggregateTevent
{
   new IObservable<ITaggregateTevent<TTevent>> TeventStream { get; }
}