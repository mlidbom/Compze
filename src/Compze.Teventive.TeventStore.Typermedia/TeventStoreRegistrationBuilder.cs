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

   ///<summary>Declares that the tevent store keeps <typeparamref name="TTaggregate"/>, whose new, empty instances <paramref name="createEmpty"/><br/>
   /// builds, and its typermedia handlers for it — save, get-for-update, the readonly-copy tueries, and the history tuery — into the<br/>
   /// endpoint's one engine: a store integration is a handler contributor like any other, declaring through the same surface as the<br/>
   /// application's own handlers.</summary>
   public TeventStoreRegistrationBuilder HandleTaggregate<TTaggregate, TTevent>(Func<TTaggregate> createEmpty)
      where TTaggregate : class, ITaggregate<TTevent>
      where TTevent : class, ITaggregateTeventWithIdentity
   {
      _teventStore.Taggregate(createEmpty);
      _registerTypermediaHandlers(TeventStoreApi.RegisterHandlersForTaggregate<TTaggregate, TTevent>);
      return this;
   }
}
