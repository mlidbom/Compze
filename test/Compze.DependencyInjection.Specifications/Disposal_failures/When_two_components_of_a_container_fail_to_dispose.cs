using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;
using Compze.Tests.Infrastructure;
using static Compze.Must.MustActions;

namespace Compze.DependencyInjection.Specifications.Disposal_failures;

///<summary>The container creates five components: a transient, a singleton that fails to dispose, a transient, a transient that fails to dispose,<br/>
/// and a transient.</summary>
public class When_two_components_of_a_container_fail_to_dispose : UniversalTestBase
{
   readonly List<string> _disposalLog = [];
   readonly IDependencyInjectionContainer _container;

   public When_two_components_of_a_container_fail_to_dispose()
   {
      var transientsInCreationOrder = new Queue<Func<Component>>([() => Component.ThatDisposes("first transient", _disposalLog),
                                                                  () => Component.ThatDisposes("second transient", _disposalLog),
                                                                  () => Component.ThatFailsToDispose("failing transient", _disposalLog),
                                                                  () => Component.ThatDisposes("third transient", _disposalLog)]);
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Singleton.For<ISingletonComponent>().CreatedBy(() => Component.ThatFailsToDispose("failing singleton", _disposalLog)));
      builder.Registrar.Register(TrackedTransient.For<ITransientComponent>().CreatedBy(() => transientsInCreationOrder.Dequeue()()));
      _container = builder.Build();

      _container.Resolve<ITransientComponent>();
      _container.Resolve<ISingletonComponent>();
      _container.Resolve<ITransientComponent>();
      _container.Resolve<ITransientComponent>();
      _container.Resolve<ITransientComponent>();
   }

   public class and_it_is_disposed : When_two_components_of_a_container_fail_to_dispose
   {
      readonly AggregateException _thrown;

      public and_it_is_disposed() => _thrown = Invoking(_container.Dispose).Must().Throw<AggregateException>().Which;

      [DependencyInjectionContainerMatrix] public void it_disposes_every_component_in_the_reverse_order_of_their_creation() =>
         _disposalLog.Must().SequenceEqual(["third transient", "failing transient", "second transient", "failing singleton", "first transient"]);

      [DependencyInjectionContainerMatrix] public void it_throws_an_AggregateException_of_both_failures_in_the_order_they_occurred() =>
         _thrown.InnerExceptions.Select(it => it.Message).Must().SequenceEqual(["The failing transient failed to dispose", "The failing singleton failed to dispose"]);
   }

   public class and_it_is_disposed_asynchronously : When_two_components_of_a_container_fail_to_dispose
   {
      AggregateException _thrown = null!;

      protected override async Task InitializeAsyncInternal() =>
         _thrown = (await InvokingAsync(async () => await _container.DisposeAsync()).Must().ThrowAsync<AggregateException>()).Which;

      [DependencyInjectionContainerMatrix] public void it_disposes_every_component_in_the_reverse_order_of_their_creation() =>
         _disposalLog.Must().SequenceEqual(["third transient", "failing transient", "second transient", "failing singleton", "first transient"]);

      [DependencyInjectionContainerMatrix] public void it_throws_an_AggregateException_of_both_failures_in_the_order_they_occurred() =>
         _thrown.InnerExceptions.Select(it => it.Message).Must().SequenceEqual(["The failing transient failed to dispose", "The failing singleton failed to dispose"]);
   }
}
