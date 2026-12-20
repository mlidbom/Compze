using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TeventStore.Wiring;

namespace Compze.Tests.Unit.CQRS.Taggregates;

///<summary>The <see cref="TaggregateDependencies"/> that the specifications use to build taggregates that no store persists: those a<br/>
/// container supplies, as for any taggregate. The container composes a tevent store that persists no class, so it reads no database.</summary>
static class ContainerTaggregateDependencies
{
   ///<summary>Those of a container whose clock is the system's.</summary>
   internal static TaggregateDependencies SystemClockDependencies { get; } = FromClock(TimeProvider.System);

   ///<summary>Those of a container whose clock is <paramref name="clock"/>, which stamps the tevents of the taggregates built with them.</summary>
   internal static TaggregateDependencies FromClock(TimeProvider clock)
   {
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.Register(Singleton.For<TimeProvider>().Instance(clock));
      builder.Registrar.TeventStore();
      using IDependencyInjectionContainer container = builder.Build();
      return container.RootResolver.Resolve<TaggregateDependencies>();
   }
}
