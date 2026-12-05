using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;
using Compze.Tests.Infrastructure;
using static Compze.Must.MustActions;

namespace Compze.DependencyInjection.Specifications.Disposal_failures;

///<summary>The container creates three transients, of which the second fails to dispose.</summary>
public class When_one_component_of_a_container_fails_to_dispose : UniversalTestBase
{
   readonly List<string> _disposalLog = [];
   readonly IDependencyInjectionContainer _container;

   public When_one_component_of_a_container_fails_to_dispose()
   {
      var transientsInCreationOrder = new Queue<Func<Component>>([() => Component.ThatDisposes("first transient", _disposalLog),
                                                                  () => Component.ThatFailsToDispose("failing transient", _disposalLog),
                                                                  () => Component.ThatDisposes("last transient", _disposalLog)]);
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(TrackedTransient.For<ITransientComponent>().CreatedBy(() => transientsInCreationOrder.Dequeue()()));
      _container = builder.Build();

      _container.Resolve<ITransientComponent>();
      _container.Resolve<ITransientComponent>();
      _container.Resolve<ITransientComponent>();
   }

   public class and_it_is_disposed : When_one_component_of_a_container_fails_to_dispose
   {
      readonly ComponentFailedToDisposeException _thrown;

      public and_it_is_disposed() => _thrown = Invoking(_container.Dispose).Must().Throw<ComponentFailedToDisposeException>().Which;

      [DependencyInjectionContainerMatrix] public void it_disposes_every_component_in_the_reverse_order_of_their_creation() =>
         _disposalLog.Must().SequenceEqual(["last transient", "failing transient", "first transient"]);

      [DependencyInjectionContainerMatrix] public void it_throws_the_failure_itself() =>
         _thrown.Message.Must().Be("The failing transient failed to dispose");
   }

   public class and_it_is_disposed_asynchronously : When_one_component_of_a_container_fails_to_dispose
   {
      ComponentFailedToDisposeException _thrown = null!;

      protected override async Task InitializeAsyncInternal() =>
         _thrown = (await InvokingAsync(async () => await _container.DisposeAsync()).Must().ThrowAsync<ComponentFailedToDisposeException>()).Which;

      [DependencyInjectionContainerMatrix] public void it_disposes_every_component_in_the_reverse_order_of_their_creation() =>
         _disposalLog.Must().SequenceEqual(["last transient", "failing transient", "first transient"]);

      [DependencyInjectionContainerMatrix] public void it_throws_the_failure_itself() =>
         _thrown.Message.Must().Be("The failing transient failed to dispose");
   }
}
