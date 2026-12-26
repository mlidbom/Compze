using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Endpoints;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.CQRS.TeventStore;

///<summary>The registrations that a tevent store rejects: what it builds with a valid one is in<br/>
/// <see cref="Given_a_tevent_store_persisting_invoices_built_with_two_services_of_the_container"/>.</summary>
public abstract class When_a_taggregate_class_is_declared_to_a_tevent_store_with_a_registration : UniversalTestBase
{
   static IDependencyInjectionContainer Compose(Action<TeventStoreBuilder> declare) =>
      TestEnv.DIContainer.SetupTestingContainer(registrar => registrar.RequireIntegrationTestTypeMappings(),
                                                configureContainer: registrar => registrar.Register(Scoped.For<ScopedService>().CreatedBy(() => new ScopedService())),
                                                declareTeventStoreTaggregates: declare);

   static Exception GetCompositionFailure(Action<TeventStoreBuilder> declare) => Invoking(() => Compose(declare)).Must().Throw<Exception>().Which;

   public class that_is_a_singleton : When_a_taggregate_class_is_declared_to_a_tevent_store_with_a_registration
   {
      readonly Exception _exception = GetCompositionFailure(store => store.Taggregate(Singleton.For<User>().CreatedBy((TaggregateDependencies dependencies) => new User(dependencies))));

      [PCT] public void composing_the_store_throws_naming_the_class() => _exception.Message.Must().Contain(typeof(User).FullName!);
      [PCT] public void the_exception_says_the_registration_must_be_a_tracked_transient() => _exception.Message.Must().Contain("the registration must be a TrackedTransient");
   }

   public class and_the_class_is_IDisposable : When_a_taggregate_class_is_declared_to_a_tevent_store_with_a_registration
   {
      readonly Exception _exception = GetCompositionFailure(store => store.Taggregate(TrackedTransient.For<DisposableUser>().CreatedBy((TaggregateDependencies dependencies) => new DisposableUser(dependencies))));

      [PCT] public void composing_the_store_throws_naming_the_class_and_saying_it_is_IDisposable() => _exception.Message.Must().Contain($"{typeof(DisposableUser).FullName} is IDisposable");
   }

   public class and_the_class_is_only_IAsyncDisposable : When_a_taggregate_class_is_declared_to_a_tevent_store_with_a_registration
   {
      readonly Exception _exception = GetCompositionFailure(store => store.Taggregate(TrackedTransient.For<AsyncDisposableUser>().CreatedBy((TaggregateDependencies dependencies) => new AsyncDisposableUser(dependencies))));

      [PCT] public void composing_the_store_throws_naming_the_class_and_saying_it_is_IAsyncDisposable() => _exception.Message.Must().Contain($"{typeof(AsyncDisposableUser).FullName} is IAsyncDisposable");
   }

   public class and_was_declared_with_a_factory_before : When_a_taggregate_class_is_declared_to_a_tevent_store_with_a_registration
   {
      readonly Exception _exception = GetCompositionFailure(store => store.Taggregate(dependencies => new User(dependencies))
                                                                         .Taggregate(TrackedTransient.For<User>().CreatedBy((TaggregateDependencies dependencies) => new User(dependencies))));

      [PCT] public void composing_the_store_throws_saying_the_class_is_declared_twice() => _exception.Message.Must().Contain($"{typeof(User).FullName} is declared twice");
   }

   public class that_takes_a_scoped_service : When_a_taggregate_class_is_declared_to_a_tevent_store_with_a_registration
   {
      readonly IDependencyInjectionContainer _container = Compose(store => store.Taggregate(TrackedTransient.For<User>().CreatedBy((TaggregateDependencies dependencies, ScopedService _) => new User(dependencies))));

      protected override async Task DisposeAsyncInternal() => await _container.StopEngineAndDisposeAsync();

      [PCT] public void the_first_build_of_an_instance_throws_naming_the_service() =>
         Invoking(() => _container.RootResolver.Resolve<ITaggregateInstantiator>().Create<User>()).Must().Throw<Exception>().Which.GetBaseException().Message.Must().Contain(nameof(ScopedService));
   }

   class ScopedService;

   ///<summary>Never built: the store rejects the class where it is declared.</summary>
   sealed class DisposableUser(TaggregateDependencies dependencies) : User(dependencies), IDisposable
   {
      public void Dispose() {}
   }

   ///<summary>Never built: the store rejects the class where it is declared.</summary>
   sealed class AsyncDisposableUser(TaggregateDependencies dependencies) : User(dependencies), IAsyncDisposable
   {
      public ValueTask DisposeAsync() => ValueTask.CompletedTask;
   }
}
