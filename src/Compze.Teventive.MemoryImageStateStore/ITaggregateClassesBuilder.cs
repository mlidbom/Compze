using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Teventive.MemoryImageStateStore;

///<summary>Declares taggregate classes that a memory image state store persists in one place, and their indexes: in the domain database<br/>
/// (<see cref="MemoryImageStateStoreBuilder.StoreInDomainDatabase"/>), in JSON files (<see cref="MemoryImageStateStoreBuilder.StoreInJsonFiles"/>),<br/>
/// or nowhere, for a store that holds them in memory only (<see cref="MemoryImageStateStoreBuilder.HoldInMemoryOnly"/>).</summary>
///<remarks>A method that declares some of an application's classes for one of these works for each of them, such as for a specification that<br/>
/// holds in memory only what the application stores in its database:<br/>
/// <c>static ITaggregateClassesBuilder DeclareVocabs(this ITaggregateClassesBuilder classes) =&gt; classes.Taggregate(dependencies =&gt; new Vocab(dependencies))</c>.</remarks>
public interface ITaggregateClassesBuilder
{
   //review-naming: ITaggregateClassesBuilder, what TaggregateRowsBuilder, TaggregateFilesBuilder and MemoryImageStateStoreBuilder.HoldInMemoryOnly
   //   have in common: declaring taggregate classes and their indexes.

   ///<summary>Declares that the store persists the taggregate class that <paramref name="createEmpty"/> builds new, empty instances of,<br/>
   /// passed the container's <see cref="TaggregateDependencies"/>, for the store to restore from snapshots and to create:<br/>
   /// <c>database.Taggregate(dependencies =&gt; new Vocab(dependencies))</c>. The class and its snapshot type are inferred from the instances it builds.</summary>
   ///<remarks>A store persists each class in one place: declaring a class twice throws.</remarks>
   ///<remarks>A factory, not a parameterless constructor, so that the taggregates can be passed what they need. To pass them services<br/>
   /// of the container, use <see cref="Taggregate{TTaggregate}(ComponentRegistration{TTaggregate})"/>.</remarks>
   ///<remarks><b>A load restores many taggregates at once,</b> on several threads (<see cref="MemoryImageStateStoreBuilder.LoadOnThreads"/>):<br/>
   /// <paramref name="createEmpty"/>, and the class's constructor and <see cref="ISnapshotable{TSelf,TSnapshot}.RestoreFrom"/>, run for different<br/>
   /// taggregates at the same time. So a restore must not share mutable state with another's, such as a cache or a table in a static field,<br/>
   /// unless that state is thread safe.</remarks>
   ITaggregateClassesBuilder Taggregate<TTaggregate, TSnapshot>(Func<TaggregateDependencies, ISnapshotable<TTaggregate, TSnapshot>> createEmpty)
      where TTaggregate : class, ITaggregate, ISnapshotable<TTaggregate, TSnapshot>;

   ///<summary>Declares that the store persists the taggregate class that <paramref name="registration"/>, a registration of the container,<br/>
   /// builds new, empty instances of: for a class whose instances need services of the container, as many as its constructor takes,<br/>
   /// besides the <see cref="TaggregateDependencies"/> it resolves as any other service, such as<br/>
   /// <c>database.Taggregate(TrackedTransient.For&lt;VocabNote&gt;().CreatedBy((TaggregateDependencies dependencies, Dictionary dictionary) =&gt; new VocabNote(dependencies, dictionary)))</c>.<br/>
   /// The snapshot type is found from the class's <see cref="ISnapshotable{TSelf,TSnapshot}"/>.</summary>
   ///<remarks>The store registers <paramref name="registration"/>, and resolves a new instance from the container's root each time it<br/>
   /// restores one: each taggregate at the load and at a reload, and each copy a unit of work gets for update. So the services are the<br/>
   /// root's, and must be singletons, since a taggregate outlives every scope: the root rejects a registration that takes a scoped<br/>
   /// service, directly or through a tracked transient it takes, when the store first restores an instance of the class. The registration<br/>
   /// must be a <see cref="Lifestyle.TrackedTransient"/>, so that each instance is new, and the class mustn't be <see cref="IDisposable"/>:<br/>
   /// the root disposes a tracked transient only with the container, so it would hold every instance the store built.<br/>
   /// <b>A taggregate's state must be its own.</b> Its services are for what it does with its own state. Reaching other taggregates<br/>
   /// through a service is what Compze doesn't recommend: a unit of work changes a private copy, so what a taggregate computes from<br/>
   /// other taggregates goes stale.</remarks>
   ///<remarks><b>A load restores many taggregates at once,</b> on several threads (<see cref="MemoryImageStateStoreBuilder.LoadOnThreads"/>): the<br/>
   /// registration, and the class's constructor and <see cref="ISnapshotable{TSelf,TSnapshot}.RestoreFrom"/>, run for different taggregates at<br/>
   /// the same time. So a restore must not share mutable state with another's, such as a cache in a service, unless that state is thread safe.</remarks>
   ITaggregateClassesBuilder Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class, ITaggregate;

   ///<summary>Declares an <see cref="ITaggregateIndex{TTaggregate,TKey}"/>, which files each <typeparamref name="TTaggregate"/> under the<br/>
   /// keys <paramref name="getKeys"/> gives from its state. The container then resolves it.</summary>
   ///<remarks>An index is declared beside a class it files: <typeparamref name="TTaggregate"/> is a class declared here, or a base class or an<br/>
   /// interface of one. An index of a base class files every taggregate of it that the store holds, wherever the store persists its class.</remarks>
   ///<remarks>An index is known by its taggregate class and key type, as the container resolves it, so a class has at most one index<br/>
   /// by each key type: two indexes of one class need key types of their own. Declaring a second throws.<br/>
   /// <paramref name="getKeys"/> gives keys from the taggregate's own state alone, the same each time for the same state, and changes<br/>
   /// nothing, since it runs on instances other threads read at the same time. A load runs it for many taggregates at once, on its<br/>
   /// threads (<see cref="MemoryImageStateStoreBuilder.LoadOnThreads"/>), so whatever it shares with its other runs, such as a cache of its own,<br/>
   /// must be thread safe.<br/>
   /// What a lookup costs, and what a lookup during a commit can find, is in <see cref="ITaggregateIndex{TTaggregate,TKey}"/>'s documentation.</remarks>
   ITaggregateClassesBuilder Index<TTaggregate, TKey>(Func<TTaggregate, IEnumerable<TKey>> getKeys) where TTaggregate : class, ITaggregate where TKey : notnull;
}
