using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;

namespace Compze.DependencyInjection.Specifications.Multi_type_registrations;

public class When_disposing_components_resolved_through_two_service_types
{
   [DependencyInjectionContainerMatrix]
   public async Task the_container_disposes_a_singleton_created_by_its_factory_once()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Singleton.For<ICounted, IAlsoCounted>().CreatedBy(() => new Counted()));

      ICounted component;
      await using(var container = builder.Build())
      {
         component = container.Resolve<ICounted>();
         container.Resolve<IAlsoCounted>().Must().Be(component);
      }

      component.Disposals.Must().Be(1);
   }

   [DependencyInjectionContainerMatrix]
   public async Task the_container_leaves_a_supplied_singleton_instance_for_its_owner_to_dispose()
   {
      using var supplied = new Counted();
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Singleton.For<ICounted, IAlsoCounted>().Instance(supplied));

      await using(var container = builder.Build())
      {
         container.Resolve<ICounted>().Must().Be(supplied);
         container.Resolve<IAlsoCounted>().Must().Be(supplied);
      }

      supplied.Disposals.Must().Be(0);
   }

   [DependencyInjectionContainerMatrix]
   public void the_scope_disposes_a_scoped_component_once()
   {
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Scoped.For<ICounted, IAlsoCounted>().CreatedBy(() => new Counted()));
      using var container = builder.Build();

      ICounted component;
      using(var scope = container.BeginScope())
      {
         component = scope.Resolve<ICounted>();
         scope.Resolve<IAlsoCounted>().Must().Be(component);
      }

      component.Disposals.Must().Be(1);
   }

   interface ICounted
   {
      int Disposals { get; }
   }

   interface IAlsoCounted;

   sealed class Counted : ICounted, IAlsoCounted, IDisposable
   {
      public int Disposals { get; private set; }
      public void Dispose() => Disposals++;
   }
}
