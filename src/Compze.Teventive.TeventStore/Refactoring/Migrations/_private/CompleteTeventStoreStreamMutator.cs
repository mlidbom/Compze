using Compze.Abstractions;
using Compze.SystemBX.CollectionsBX.GenericBX;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations._internal;
using Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations;
using Compze.Teventive.Taggregates.Tevents._internal;

namespace Compze.Teventive.TeventStore.Refactoring.Migrations._private;

abstract class CompleteTeventStoreStreamMutator
{
   public static ICompleteTeventStreamMutator Create(IReadOnlyList<ITeventMigration> teventMigrationFactories) => teventMigrationFactories.Any()
                                                                                                                  ? new TeventMigrationMutator(teventMigrationFactories)
                                                                                                                  : new TaggregateVersionAssigner();

   class TaggregateVersionAssigner : ICompleteTeventStreamMutator
   {
      readonly Dictionary<EntityId, int> _taggregateVersions = new();

      public IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> Mutate(IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> teventStream)
      {
         foreach(var wrappedTevent in teventStream)
         {
            var version = _taggregateVersions.GetOrAddNewValue(wrappedTevent.Tevent.TaggregateId) + 1;
            _taggregateVersions[wrappedTevent.Tevent.TaggregateId] = version;
            ((IMutableTaggregateTevent)wrappedTevent.Tevent).SetTaggregateVersionInternal(version);
            yield return wrappedTevent;
         }
      }
   }

   class TeventMigrationMutator(IReadOnlyList<ITeventMigration> teventMigrationFactories) : ICompleteTeventStreamMutator
   {
      readonly IReadOnlyList<ITeventMigration> _teventMigrationFactories = teventMigrationFactories;
      readonly Dictionary<EntityId, ISingleTaggregateInstanceTeventStreamMutator> _taggregateMutatorsCache = new();

      public IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> Mutate(IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> teventStream)
      {
         foreach(var wrappedTevent in teventStream)
         {
            var mutatedTevents = _taggregateMutatorsCache.GetOrAdd(
               wrappedTevent.Tevent.TaggregateId,
               () => SingleTaggregateInstanceTeventStreamMutator.Create(wrappedTevent, _teventMigrationFactories)
            ).Mutate(wrappedTevent);

            foreach(var mutatedTevent in mutatedTevents)
            {
               yield return mutatedTevent;
            }
         }

         // ReSharper disable once ForeachCanBePartlyConvertedToTueryUsingAnotherGetEnumerator
         foreach (var mutator in _taggregateMutatorsCache)
         {
            foreach (var finalTevent in mutator.Value.CompleteTaggregateHistory())
            {
               yield return finalTevent;
            }
         }
      }
   }
}
