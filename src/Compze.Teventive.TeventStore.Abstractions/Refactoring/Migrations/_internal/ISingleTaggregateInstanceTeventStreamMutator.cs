using Compze.Teventive.Taggregates.Tevents;

namespace Compze.Teventive.TeventStore.Abstractions.Refactoring.Migrations._internal;

///<summary>Implementations are responsible for mutating the tevents of one taggregate instance. Callers are required to call <see cref="Mutate"/> with each tevent in order and to end by calling <see cref="CompleteTaggregateHistory"/></summary>
interface ISingleTaggregateInstanceTeventStreamMutator
{
   IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> Mutate(ITaggregateTevent<ITaggregateTeventWithIdentity> wrappedTevent);
   IEnumerable<ITaggregateTevent<ITaggregateTeventWithIdentity>> CompleteTaggregateHistory();
}