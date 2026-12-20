using Compze.Abstractions;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.TeventStore.Abstractions;

///<summary>Reads what only the tevent store can, since it stores each taggregate as its history: a taggregate's history, and the<br/>
/// taggregate as it was at a version of it.</summary>
///<remarks>A taggregate as it is now is read through the <see cref="ITaggregateStoreReader"/>, which reads every store.</remarks>
public interface ITeventStoreReader
{
   ///<summary>The taggregate's persisted history: its wrapped tevents exactly as published and stored, publisher identity included.</summary>
   IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> GetHistory(EntityId taggregateId);

   ///<summary>The <typeparamref name="TTaggregate"/> <paramref name="taggregateId"/> as it was at <paramref name="version"/>, built from its<br/>
   /// history up to that version. Read only: publishing on it throws.</summary>
   ///<remarks>Throws an <see cref="ArgumentOutOfRangeException"/> if the tevent store persists no history of a <typeparamref name="TTaggregate"/><br/>
   /// with that id. As for <see cref="ITaggregateStoreReader.Get{TTaggregate}"/>, the class and the id together are the key: the history of<br/>
   /// a taggregate of another class is none.</remarks>
   TTaggregate GetReadonlyCopyOfVersion<TTaggregate>(EntityId taggregateId, int version) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>;
}
