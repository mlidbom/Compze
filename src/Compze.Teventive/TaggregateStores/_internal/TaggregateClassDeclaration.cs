using Compze.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>The one declaration of a taggregate class, made where the store that keeps it is composed: how new, empty instances of the<br/>
/// class are built. <see cref="TaggregateInstantiator"/> builds every instance of the class by it.</summary>
sealed class TaggregateClassDeclaration
{
   readonly Func<IRootResolver, ITaggregate> _createEmptyWith;

   TaggregateClassDeclaration(Type taggregateClass, Func<IRootResolver, ITaggregate> createEmptyWith)
   {
      Class = taggregateClass;
      _createEmptyWith = createEmptyWith;
   }

   ///<summary>Declares <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/> builds.</summary>
   internal static TaggregateClassDeclaration BuiltBy<TTaggregate>(Func<TTaggregate> createEmpty) where TTaggregate : class, ITaggregate =>
      new(typeof(TTaggregate), _ => createEmpty());

   ///<summary>Declares <typeparamref name="TTaggregate"/>, whose new, empty instances its registration in the container builds, resolved<br/>
   /// from the container's root.</summary>
   internal static TaggregateClassDeclaration ResolvedFromTheRoot<TTaggregate>() where TTaggregate : class, ITaggregate =>
      new(typeof(TTaggregate), resolver => resolver.Resolve<TTaggregate>());

   ///<summary>The class itself: an instance is of this exact class, never of a subclass of it.</summary>
   internal Type Class { get; }

   ///<summary>A new, empty instance of <see cref="Class"/>, whose registration, if it is declared with one, <paramref name="resolver"/> resolves.</summary>
   internal ITaggregate NewInstance(IRootResolver resolver)
   {
      var instance = _createEmptyWith(resolver);
      State.Assert(instance.GetType() == Class, () => $"The factory declared for {Class.FullName} built a {instance.GetType().FullName}. Declare each taggregate class with a factory of its own.");
      return instance;
   }
}
