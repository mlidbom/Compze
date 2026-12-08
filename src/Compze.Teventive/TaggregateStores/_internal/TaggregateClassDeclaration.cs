using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>The one declaration of a taggregate class, made where the store that keeps it is composed: how new, empty instances of the<br/>
/// class are built. <see cref="TaggregateInstantiator"/> builds every instance of the class by it.</summary>
sealed class TaggregateClassDeclaration
{
   readonly Func<IRootResolver, TaggregateDependencies, ITaggregate> _createEmptyWith;

   TaggregateClassDeclaration(Type taggregateClass, Func<IRootResolver, TaggregateDependencies, ITaggregate> createEmptyWith)
   {
      Class = taggregateClass;
      _createEmptyWith = createEmptyWith;
   }

   ///<summary>Declares <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/> builds, handed the<br/>
   /// container's <see cref="TaggregateDependencies"/>.</summary>
   internal static TaggregateClassDeclaration BuiltBy<TTaggregate>(Func<TaggregateDependencies, TTaggregate> createEmpty) where TTaggregate : class, ITaggregate =>
      new(typeof(TTaggregate), (_, dependencies) => createEmpty(dependencies));

   ///<summary>Declares <typeparamref name="TTaggregate"/>, whose new, empty instances its registration in the container builds, resolved<br/>
   /// from the container's root.</summary>
   internal static TaggregateClassDeclaration ResolvedFromTheRoot<TTaggregate>() where TTaggregate : class, ITaggregate =>
      new(typeof(TTaggregate), (resolver, _) => resolver.Resolve<TTaggregate>());

   ///<summary>The class itself: an instance is of this exact class, never of a subclass of it.</summary>
   internal Type Class { get; }

   ///<summary>A new, empty instance of <see cref="Class"/>, built by its factory, handed <paramref name="dependencies"/>, or by its<br/>
   /// registration, which <paramref name="resolver"/> resolves.</summary>
   internal ITaggregate NewInstance(IRootResolver resolver, TaggregateDependencies dependencies)
   {
      var instance = _createEmptyWith(resolver, dependencies);
      State.Assert(instance.GetType() == Class, () => $"The factory declared for {Class.FullName} built a {instance.GetType().FullName}. Declare each taggregate class with a factory of its own.");
      return instance;
   }
}
