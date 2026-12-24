using Compze.Abstractions;
using Compze.Internals.Contracts;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.TeventStore._private;

///<summary>The <see cref="ITeventStoreReader"/> of a container: the histories the tevent store persists.</summary>
sealed class TeventStoreReader : ITeventStoreReader
{
   readonly TaggregateTeventStore _store;

   internal TeventStoreReader(TaggregateTeventStore store) => _store = store;

   public IReadOnlyList<ITaggregateTevent<ITaggregateTeventWithIdentity>> GetHistory(EntityId taggregateId) => _store.TeventStore.GetTaggregateHistory(taggregateId);

   public TTaggregate GetReadOnlyCopyOfVersion<TTaggregate>(EntityId taggregateId, int version) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
   {
      Argument.Assert(version > 0);
      var history = GetHistory(taggregateId);
      var taggregate = _store.RestoreReadOnlyVersion<TTaggregate>(taggregateId, [..history.Where(it => it.Tevent.TaggregateVersion <= version)]).Taggregate;
      Argument.Assert(version <= history.Count, $"Taggregate {taggregateId} has no version {version}: its latest is {history.Count}.");
      return taggregate;
   }
}
