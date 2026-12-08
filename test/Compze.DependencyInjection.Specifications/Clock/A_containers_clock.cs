using Compze.DependencyInjection.Specifications.Infrastructure;
using Compze.Must;

namespace Compze.DependencyInjection.Specifications.Clock;

///<summary>Every container resolves a <see cref="TimeProvider"/>: the one registered in it, or else <see cref="TimeProvider.System"/>.</summary>
public class A_containers_clock
{
   [DependencyInjectionContainerMatrix]
   public void is_TimeProvider_System_when_nothing_registers_one()
   {
      using var container = DependencyInjectionContainerFactory.CreateContainerBuilder().Build();
      container.Resolve<TimeProvider>().Must().ReferenceEqual(TimeProvider.System);
   }

   [DependencyInjectionContainerMatrix]
   public void is_the_registered_clock_when_one_is_registered()
   {
      var clock = new AClock();
      var builder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      builder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));

      using var container = builder.Build();
      container.Resolve<TimeProvider>().Must().ReferenceEqual(clock);
   }

   [DependencyInjectionContainerMatrix]
   public void in_a_clone_of_a_container_that_registered_one_is_that_clock()
   {
      var clock = new AClock();
      var sourceBuilder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      sourceBuilder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));

      using var source = sourceBuilder.Build();
      using var clone = source.CreateCloneContainerBuilder().Build();
      clone.Resolve<TimeProvider>().Must().ReferenceEqual(clock);
   }

   [DependencyInjectionContainerMatrix]
   public void in_a_clone_of_a_container_that_registered_none_is_the_clock_the_clone_registers()
   {
      using var source = DependencyInjectionContainerFactory.CreateContainerBuilder().Build();
      var clock = new AClock();
      var cloneBuilder = source.CreateCloneContainerBuilder();
      cloneBuilder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));

      using var clone = cloneBuilder.Build();
      clone.Resolve<TimeProvider>().Must().ReferenceEqual(clock);
   }

   [DependencyInjectionContainerMatrix]
   public void in_a_clone_where_neither_registered_one_is_TimeProvider_System()
   {
      using var source = DependencyInjectionContainerFactory.CreateContainerBuilder().Build();
      using var clone = source.CreateCloneContainerBuilder().Build();
      clone.Resolve<TimeProvider>().Must().ReferenceEqual(TimeProvider.System);
   }

   [DependencyInjectionContainerMatrix]
   public void in_a_child_of_a_container_that_registered_none_is_the_clock_the_child_registers()
   {
      using var parent = DependencyInjectionContainerFactory.CreateContainerBuilder().Build();
      var clock = new AClock();
      var childBuilder = parent.CreateChildContainerBuilder();
      childBuilder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));

      using var child = childBuilder.Build();
      child.Resolve<TimeProvider>().Must().ReferenceEqual(clock);
   }

   [DependencyInjectionContainerMatrix]
   public void in_a_child_of_a_container_that_registered_one_is_the_parents_clock()
   {
      var clock = new AClock();
      var parentBuilder = DependencyInjectionContainerFactory.CreateContainerBuilder();
      parentBuilder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));

      using var parent = parentBuilder.Build();
      using var child = parent.CreateChildContainerBuilder().Build();
      child.Resolve<TimeProvider>().Must().ReferenceEqual(clock);
   }

   ///<summary>A clock of the test's own, told apart from <see cref="TimeProvider.System"/> by its identity.</summary>
   sealed class AClock : TimeProvider;
}
