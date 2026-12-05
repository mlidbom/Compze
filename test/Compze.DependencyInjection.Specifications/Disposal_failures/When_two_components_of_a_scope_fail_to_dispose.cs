using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;
using Compze.Tests.Infrastructure;
using static Compze.Must.MustActions;

namespace Compze.DependencyInjection.Specifications.Disposal_failures;

///<summary>The scope creates five components: a transient, a scoped component that fails to dispose, a transient, a transient that fails to<br/>
/// dispose, and a transient.</summary>
public class When_two_components_of_a_scope_fail_to_dispose : UniversalTestBase
{
   readonly List<string> _disposalLog = [];
   readonly IDependencyInjectionContainer _container;
   readonly IScope _scope;

   public When_two_components_of_a_scope_fail_to_dispose()
   {
      var transientsInCreationOrder = new Queue<Func<Component>>([() => Component.ThatDisposes("first transient", _disposalLog),
                                                                  () => Component.ThatDisposes("second transient", _disposalLog),
                                                                  () => Component.ThatFailsToDispose("failing transient", _disposalLog),
                                                                  () => Component.ThatDisposes("third transient", _disposalLog)]);
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<IScopedComponent>().CreatedBy(() => Component.ThatFailsToDispose("failing scoped component", _disposalLog)));
      builder.Registrar.Register(TrackedTransient.For<ITransientComponent>().CreatedBy(() => transientsInCreationOrder.Dequeue()()));
      _container = builder.Build();
      _scope = _container.BeginScope();

      _scope.Resolve<ITransientComponent>();
      _scope.Resolve<IScopedComponent>();
      _scope.Resolve<ITransientComponent>();
      _scope.Resolve<ITransientComponent>();
      _scope.Resolve<ITransientComponent>();
   }

   protected override void DisposeInternal() => _container.Dispose();

   public class and_the_scope_is_disposed : When_two_components_of_a_scope_fail_to_dispose
   {
      readonly AggregateException _thrown;

      public and_the_scope_is_disposed() => _thrown = Invoking(_scope.Dispose).Must().Throw<AggregateException>().Which;

      [DependencyInjectionContainerMatrix] public void it_disposes_every_component_in_the_reverse_order_of_their_creation() =>
         _disposalLog.Must().SequenceEqual(["third transient", "failing transient", "second transient", "failing scoped component", "first transient"]);

      [DependencyInjectionContainerMatrix] public void it_throws_an_AggregateException_of_both_failures_in_the_order_they_occurred() =>
         _thrown.InnerExceptions.Select(it => it.Message).Must().SequenceEqual(["The failing transient failed to dispose", "The failing scoped component failed to dispose"]);
   }
}
