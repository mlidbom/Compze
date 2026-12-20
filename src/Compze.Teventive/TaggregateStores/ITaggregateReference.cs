using Compze.Abstractions;

namespace Compze.Teventive.TaggregateStores;

///<summary>Stands for one taggregate of a store for as long as it exists: what code holds across units of work, never an instance.<br/>
/// An instance is one version of the taggregate's state, and a commit that changes the taggregate replaces it.</summary>
///<remarks>A reference only reads: a unit of work changes the taggregate it stands for by getting it for update by its <see cref="Id"/>,<br/>
/// from <see cref="ITaggregateStoreUpdater.GetForUpdate{TTaggregate}"/>. It finds the ambient unit of work from the ambient transaction<br/>
/// alone, so code that holds one needs no session passed down to it to read the unit of work's own instance.<br/>
/// Two references are equal when they stand for the same taggregate of the same store, whatever class each was requested as, so<br/>
/// they can be stored in sets and used as keys.</remarks>
public interface ITaggregateReference<out TTaggregate> where TTaggregate : class, ITaggregate
{
   ///<summary>The id of the taggregate this reference stands for.</summary>
   EntityId Id { get; }

   ///<summary>The taggregate now, as <see cref="ITaggregateStoreReader.Get{TTaggregate}"/> gets it: inside a unit of work that holds it,<br/>
   /// the unit of work's own instance; otherwise the taggregate as last committed, read only.</summary>
   ///<remarks>Each read of it is a read of the store, at the store's cost: for the memory image state store a lookup of the one instance<br/>
   /// it holds, for the tevent store a new instance built from the taggregate's history. So code that uses the taggregate several<br/>
   /// times in a row reads it once.</remarks>
   ///<remarks>Throws an <see cref="ArgumentOutOfRangeException"/> while no store holds a <typeparamref name="TTaggregate"/> with the<br/>
   /// <see cref="Id"/>: before it is added, and after it is deleted. Inside the unit of work that deletes it, that is from its<br/>
   /// <see cref="Taggregates.Tevents.ITaggregateDeletedTevent"/> on; everywhere else, once that unit of work has committed, and until<br/>
   /// then the taggregate as last committed is read. As for <see cref="ITaggregateStoreReader.Get{TTaggregate}"/>, the class and the id<br/>
   /// together are the key, so it throws too for an id the store holds as a taggregate of another class.<br/>
   /// Read <see cref="ITaggregateReferenceCE.get_CurrentIfPresent{TTaggregate}">CurrentIfPresent</see> when the taggregate may already be gone.<br/>
   /// A view that may outlive a deletion, such as a row a UI reads between the commit and the notification that reaches it, retains the<br/>
   /// last instance it got, and refreshes it when notified.</remarks>
   TTaggregate Current { get; }

   internal TTaggregate? CurrentOrNull { get; }
}
