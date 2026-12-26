using Compze.Internals.Contracts;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;

namespace Compze.Teventive.TaggregateStores._internal;

///<summary>The one declaration of a taggregate class, made where the store that persists it is composed: how new, empty instances of the<br/>
/// class are built. <see cref="TaggregateInstantiator"/> builds every instance of the class by it.</summary>
sealed class TaggregateClassDeclaration
{
   readonly Func<IRootResolver, TaggregateDependencies, ITaggregate> _instanceFactory;

   TaggregateClassDeclaration(Type taggregateClass, Func<IRootResolver, TaggregateDependencies, ITaggregate> instanceFactory)
   {
      Class = taggregateClass;
      _instanceFactory = instanceFactory;
   }

   ///<summary>Declares <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/> builds, using the<br/>
   /// container's <see cref="TaggregateDependencies"/>.</summary>
   internal static TaggregateClassDeclaration FromFactory<TTaggregate>(Func<TaggregateDependencies, TTaggregate> createEmpty) where TTaggregate : class, ITaggregate =>
      new(typeof(TTaggregate), (_, dependencies) => createEmpty(dependencies));

   ///<summary>Declares <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="registration"/> builds, resolved from<br/>
   /// the container's root. The store that persists the class registers it with the container.</summary>
   internal static TaggregateClassDeclaration FromRegistration<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class, ITaggregate
   {
      AssertBuildsNewInstances(registration);
      AssertNotDisposable<TTaggregate>();
      return new TaggregateClassDeclaration(typeof(TTaggregate), (resolver, _) => resolver.Resolve<TTaggregate>());
   }

   ///<summary>The class itself: an instance is of this exact class, never of a subclass of it.</summary>
   internal Type Class { get; }

   ///<summary>A new, empty instance of <see cref="Class"/>, built by its factory, using <paramref name="dependencies"/>, or by its<br/>
   /// registration, which <paramref name="resolver"/> resolves.</summary>
   internal ITaggregate CreateInstance(IRootResolver resolver, TaggregateDependencies dependencies)
   {
      var instance = _instanceFactory(resolver, dependencies);
      State.Assert(instance.GetType() == Class, $"The factory or registration declared for {Class.FullName} built a {instance.GetType().FullName}. Declare each taggregate class with a factory or registration of its own.");
      return instance;
   }

   static void AssertBuildsNewInstances<TTaggregate>(ComponentRegistration<TTaggregate> registration) where TTaggregate : class =>
      Argument.Assert(registration.Lifestyle == Lifestyle.TrackedTransient,
                      $"{typeof(TTaggregate).FullName} is declared to a taggregate store with a {registration.Lifestyle} registration. The store builds a new instance each time it creates or restores one, so the registration must be a {nameof(Lifestyle.TrackedTransient)}: TrackedTransient.For<{typeof(TTaggregate).Name}>().CreatedBy(...).");

   static void AssertNotDisposable<TTaggregate>()
   {
      foreach(var disposableInterface in (Type[])[typeof(IDisposable), typeof(IAsyncDisposable)])
         Argument.Assert(!typeof(TTaggregate).IsAssignableTo(disposableInterface),
                         $"{typeof(TTaggregate).FullName} is {disposableInterface.Name}. A taggregate store builds a class declared with a registration through the container's root, which disposes a tracked transient only with the container, so the container would hold every instance the store built. A taggregate class declared with a registration can't be disposable.");
   }
}
