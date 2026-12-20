using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.TaggregateStores._private;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>The container's <see cref="ITaggregateInstantiator"/>: builds each taggregate class by the one declaration of it, which the<br/>
/// store that keeps it holds, for the stores, which build every instance through it, and for code that builds one outside them.</summary>
sealed class TaggregateInstantiator : ITaggregateInstantiator
{
   readonly IRootResolver _resolver;
   readonly TaggregateDependencies _dependencies;
   readonly IReadOnlyDictionary<Type, TaggregateClassDeclaration> _declarationsByClass;

   internal TaggregateInstantiator(IRootResolver resolver, TaggregateDependencies dependencies, IEnumerable<TaggregateClassDeclarationsOfAStore> stores)
   {
      _resolver = resolver;
      _dependencies = dependencies;
      var declarations = stores.SelectMany(it => it.Declarations).ToList();
      var declaredTwice = declarations.GroupBy(it => it.Class).Where(it => it.Count() > 1).Select(it => it.Key.FullName).ToList();
      State.Assert(declaredTwice.None(), $"More than one taggregate store is declared to persist {string.Join(", ", declaredTwice)}. Each taggregate class is persisted by one store, and declared where that store is composed.");
      _declarationsByClass = declarations.ToDictionary(it => it.Class);
   }

   public TTaggregate Create<TTaggregate>() where TTaggregate : class, ITaggregate => (TTaggregate)NewInstanceOf(typeof(TTaggregate));

   ///<summary>A new, empty instance of <paramref name="taggregateClass"/>, built by its declaration.</summary>
   internal ITaggregate NewInstanceOf(Type taggregateClass)
   {
      State.Assert(_declarationsByClass.ContainsKey(taggregateClass),
                   $"No taggregate store is declared to persist {taggregateClass.FullName}, so nothing says how to build one. Declare the class where the store that persists it is composed. {DescriptionOfTheDeclaredClasses()}");
      return _declarationsByClass[taggregateClass].NewInstance(_resolver, _dependencies);
   }

   string DescriptionOfTheDeclaredClasses() =>
      _declarationsByClass.Count == 0
         ? "This container declares no taggregate class."
         : $"The declared classes: {string.Join(", ", _declarationsByClass.Keys.Select(it => it.FullName))}.";
}
