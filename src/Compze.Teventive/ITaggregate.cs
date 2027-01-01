using Compze.Abstractions;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive;

public interface ITaggregate : ITentity
{
   ///<summary>How many changes the taggregate has been through: at least 1 once it exists, and one more for each tevent it publishes.</summary>
   ///<remarks>Every store persists it, so it continues across restarts, and of two versions of a taggregate the higher is the newer. A<br/>
   /// tevent store counts the tevents of the taggregate's history, and a memory image state store persists the version with the<br/>
   /// taggregate's state. Only storage that is set back to an earlier state, as by restoring a backup, sets the version back with it.</remarks>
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