using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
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
   readonly IComponentRegistrar _registrar;
   readonly Dictionary<Type, Action<ITaggregateTypeValidator>> _taggregateClasses = new();
   readonly List<TaggregateClassDeclaration> _classDeclarations = [];

   ///<summary><paramref name="registrar"/> is that of the container the store is composed into.</summary>
   internal TeventStoreBuilder(IComponentRegistrar registrar) => _registrar = registrar;

   ///<summary>Declares that the store persists <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/><br/>
   /// builds, passed the container's <see cref="TaggregateDependencies"/>: each one the store builds from a history, and each one<br/>
   /// created new. Such as <c>store.Taggregate(dependencies =&gt; new User(dependencies))</c>.</summary>
   ///<remarks>To pass the taggregates services of the container, use <see cref="Taggregate{TTaggregate}(ComponentRegistration{TTaggregate})"/>.</remarks>
   public TeventStoreBuilder Taggregate<TTaggregate>(Func<TaggregateDependencies, TTaggregate> createEmpty) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
   {
      Add<TTaggregate>(TaggregateClassDeclaration.FromFactory(createEmpty));
      return this;
   }

   ///<summary>Declares that the store persists <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="registration"/>, a<br/>
   /// registration of the container, builds: for a class whose instances need services of the container, as many as its constructor<br/>
   /// takes, besides the <see cref="TaggregateDependencies"/> it resolves as any other service, such as<br/>
   /// <c>store.Taggregate(TrackedTransient.For&lt;Invoice&gt;().CreatedBy((TaggregateDependencies dependencies, TaxRates taxRates) =&gt; new Invoice(dependencies, taxRates)))</c>.</summary>
   ///<remarks>The store registers <paramref name="registration"/>, and resolves a new instance from the container's root each time it<br/>
   /// builds one: each one it builds from a history, and each one created new. So the services are the root's, and must be singletons:<br/>
   /// the root rejects a registration that takes a scoped service, directly or through a tracked transient it takes, when the store<br/>
   /// first builds an instance of the class. The registration must be a <see cref="Lifestyle.TrackedTransient"/>, so that each instance<br/>
   /// is new, and the class mustn't be <see cref="IDisposable"/> or <see cref="IAsyncDisposable"/>: the root disposes a tracked<br/>
   /// transient only with the container, so it would hold every instance the store built.</remarks>
   ///<remarks><b>To read another taggregate,</b> take the <see cref="TaggregateStores.ITaggregateStoreReader"/> and hold an<br/>
   /// <see cref="TaggregateStores.ITaggregateReference{TTaggregate}"/>, not an instance: an instance is one version of the taggregate.<br/>
   /// The store builds a taggregate from its history each time it is read, and that determines what reading another one means:<br/>
   /// An applier runs again at every such build, so what it reads of another taggregate is that taggregate as it is now, not as it<br/>
   /// was when the tevent was published.<br/>
   /// The invariants are asserted at the end of every such build, against the other taggregate as it is now. So a later change to the<br/>
   /// other one can make this one fail to load, for every reader and for update, until the other one, or the invariant, is changed.<br/>
   /// And if the invariants of two taggregates each read the other, building either builds the other, without end, and the process<br/>
   /// ends with a stack overflow.<br/>
   /// Each read of <see cref="TaggregateStores.ITaggregateReference{TTaggregate}.Current"/> queries the database and replays the other<br/>
   /// taggregate's history, unless the unit of work holds that taggregate.</remarks>
   public TeventStoreBuilder Taggregate<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
   {
      Add<TTaggregate>(TaggregateClassDeclaration.FromRegistration(registration));
      _registrar.Register(registration);
      return this;
   }

   void Add<TTaggregate>(TaggregateClassDeclaration declaration) where TTaggregate : class, ITaggregate<ITaggregateTeventWithIdentity>
   {
      State.Assert(!_taggregateClasses.ContainsKey(typeof(TTaggregate)), $"{typeof(TTaggregate).FullName} is declared twice for the tevent store.");
      _taggregateClasses.Add(typeof(TTaggregate), validator => validator.AssertIsValid<TTaggregate>());
      _classDeclarations.Add(declaration);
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
