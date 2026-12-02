using Compze.DependencyInjection.Abstractions;

namespace Compze.Hosting.Testing.Wiring;

public static class ContainerCloner
{
   ///<summary>Builds a new container from a clone of this container's registrations. Components registered to delegate to the parent retain their root instances.</summary>
   public static IDependencyInjectionContainer CloneAndBuild(this IDependencyInjectionContainer @this) =>
      @this.CreateCloneContainerBuilder().Build();
}
