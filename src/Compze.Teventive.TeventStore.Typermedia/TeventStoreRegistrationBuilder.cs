using Compze.DependencyInjection;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Typermedia;
using Compze.Teventive.Taggregates.Tevents;
using Compze.Teventive.TeventStore.Wiring;
using Compze.TypeIdentifiers.DependencyInjection;

namespace Compze.Teventive.TeventStore.Typermedia;

public static class TeventStoreTypermediaRegistrar
{
   public static TeventStoreRegistrationBuilder RegisterTeventStore(this ExactlyOnceEndpointBuilder @this)
   {
      //The store's typermedia surface puts its own tessage types on the wire; the store proper requires the rest where it registers.
      TeventStoreBuilder? teventStore = null;
      @this.Registrar.RequireMappedTypesFromAssemblyContaining<TeventStoreApi>()
                     .TeventStore(declare: it => teventStore = it);
      return new TeventStoreRegistrationBuilder(register => @this.RegisterTypermediaHandlers(register), teventStore!);
   }
}

public class TeventStoreRegistrationBuilder
{
   readonly Action<Action<ITypermediaHandlerRegistrar>> _registerTypermediaHandlers;
   readonly TeventStoreBuilder _teventStore;

   ///<remarks><paramref name="teventStore"/> declares the store's classes until the container is built, when the store is.</remarks>
   internal TeventStoreRegistrationBuilder(Action<Action<ITypermediaHandlerRegistrar>> registerTypermediaHandlers, TeventStoreBuilder teventStore)
   {
      _registerTypermediaHandlers = registerTypermediaHandlers;
      _teventStore = teventStore;
   }

   ///<summary>Declares that the tevent store persists <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/><br/>
   /// builds, passed the container's <see cref="TaggregateDependencies"/>, and its typermedia handlers for it — create, get-for-update,<br/>
   /// the readonly-copy tueries, and the history tuery — into the endpoint's one engine: a store integration is a handler contributor<br/>
   /// like any other, declaring through the same surface as the application's own handlers.</summary>
   public TeventStoreRegistrationBuilder HandleTaggregate<TTaggregate, TTevent>(Func<TaggregateDependencies, TTaggregate> createEmpty)
      where TTaggregate : class, ITaggregate<TTevent>
      where TTevent : class, ITaggregateTeventWithIdentity
   {
      _teventStore.Taggregate(createEmpty);
      return RegisterHandlers<TTaggregate, TTevent>();
   }

   ///<summary>As <see cref="HandleTaggregate{TTaggregate,TTevent}(Func{TaggregateDependencies,TTaggregate})"/>, for a class whose instances need<br/>
   /// services of the container: <paramref name="registration"/>, a registration of the container, builds its new, empty instances.</summary>
   ///<remarks>What the store requires of the registration and of the class, and what reading another taggregate means in the tevent store, is<br/>
   /// in <see cref="TeventStoreBuilder.Taggregate{TTaggregate}(ComponentRegistration{TTaggregate})"/>'s documentation.</remarks>
   public TeventStoreRegistrationBuilder HandleTaggregate<TTaggregate, TTevent>(ComponentRegistration<TTaggregate> registration)
      where TTaggregate : class, ITaggregate<TTevent>
      where TTevent : class, ITaggregateTeventWithIdentity
   {
      _teventStore.Taggregate(registration);
      return RegisterHandlers<TTaggregate, TTevent>();
   }

   TeventStoreRegistrationBuilder RegisterHandlers<TTaggregate, TTevent>()
      where TTaggregate : class, ITaggregate<TTevent>
      where TTevent : class, ITaggregateTeventWithIdentity
   {
      _registerTypermediaHandlers(TeventStoreApi.RegisterHandlersForTaggregate<TTaggregate, TTevent>);
      return this;
   }
}
