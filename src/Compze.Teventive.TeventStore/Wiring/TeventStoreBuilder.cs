using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Internals.Contracts;
using Compze.Teventive._internal;
using Compze.Teventive.TaggregateStores._internal;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore._private;
using static Compze.Internals.Contracts.Contract;

namespace Compze.Teventive.TeventStore.Wiring;

///<summary>Declares, where a tevent store is composed, the taggregate classes it persists. The container's<br/>
/// <see cref="TaggregateStores.ITaggregateStoreUpdater"/> and <see cref="TaggregateStores.ITaggregateStoreReader"/> route each of them to the<br/>
/// tevent store.</summary>
public sealed class TeventStoreBuilder
{
   readonly Dictionary<Type, Action<ITaggregateTypeValidator>> _taggregateClasses = new();
   readonly List<TaggregateClassDeclaration> _classDeclarations = [];

   internal TeventStoreBuilder() {}

   ///<summary>Declares that the store persists <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/><br/>
   /// builds, passed the container's <see cref="TaggregateDependencies"/>: each one the store builds from a history, and each one<br/>
   /// created new. Such as <c>store.Taggregate(dependencies =&gt; new User(dependencies))</c>.</summary>
   public TeventStoreBuilder Taggregate<TTaggregate>(Func<TaggregateDependencies, TTaggregate> createEmpty) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
   {
      State.Assert(!_taggregateClasses.ContainsKey(typeof(TTaggregate)), $"{typeof(TTaggregate).FullName} is declared twice for the tevent store.");
      _taggregateClasses.Add(typeof(TTaggregate), validator => validator.AssertIsValid<TTaggregate>());
      _classDeclarations.Add(TaggregateClassDeclaration.FromFactory(createEmpty));
      return this;
   }

   ///<summary>The declarations of the classes declared by now.</summary>
   internal IEnumerable<TaggregateClassDeclaration> ClassDeclarations() => _classDeclarations;

   ///<summary>The store, persisting the classes declared by now, each of them checked by <paramref name="validator"/>, and building their<br/>
   /// instances through <paramref name="instantiator"/>.</summary>
   internal TaggregateTeventStore Build(_private.TeventStore teventStore, TaggregateUnitsOfWork unitsOfWork, ITaggregateTypeValidator validator, TaggregateInstantiator instantiator)
   {
      foreach(var assertIsValid in _taggregateClasses.Values) assertIsValid(validator);
      return new TaggregateTeventStore(teventStore, unitsOfWork, [.._taggregateClasses.Keys], instantiator);
   }
}
