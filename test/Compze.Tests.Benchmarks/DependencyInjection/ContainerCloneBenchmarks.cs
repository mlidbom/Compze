using System.Reflection;
using BenchmarkDotNet.Attributes;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DependencyInjection.Microsoft;
using Compze.Internals.Logging;

namespace Compze.Tests.Benchmarks.DependencyInjection;

///<summary>What cloning a container costs: the clone's builder receives each of the source container's registrations in a call of its own,<br/>
/// as a testing host's builder does for each endpoint it starts, and then builds. Measured for containers of<br/>
/// <see cref="Registrations"/> components, each a scoped component taking the one registered before it.</summary>
///<remarks>A test run that starts hundreds of endpoints clones the host's container for each, so a cost that grows with the square of the<br/>
/// registrations, such as checking each new registration against every one before it, adds up there. The Microsoft container is used,<br/>
/// since what is measured here is Compze's own builder.</remarks>
[MemoryDiagnoser]
public class ContainerCloneBenchmarks
{
   [Params(100, 400)] public int Registrations { get; set; }

   IDependencyInjectionContainer _containerToClone = null!;

   [GlobalSetup] public void BuildTheContainerToClone()
   {
      CompzeLogger.LogLevel = LogLevel.Warning; // Each clone logs a line at Info, and writing it to the console would cost more than what is measured.
      var builder = new MicrosoftContainerBuilder();
      builder.Registrar.Register([..DistinctComponentRegistrations(Registrations)]);
      _containerToClone = builder.Build();
   }

   [GlobalCleanup] public void DisposeTheContainerToClone() => _containerToClone.Dispose();

   [Benchmark] public IContainerBuilder Registering_the_components_in_the_clones_builder() => _containerToClone.CreateCloneContainerBuilder();

   [Benchmark] public void Registering_the_components_in_the_clones_builder_and_building_it()
   {
      using var clone = _containerToClone.CreateCloneContainerBuilder().Build();
   }

   static IEnumerable<ComponentRegistration> DistinctComponentRegistrations(int count)
   {
      var distinguishingTypes = typeof(object).Assembly.GetExportedTypes().Where(CanBeATypeArgument).Take(count + 1).ToList();
      return distinguishingTypes.Zip(distinguishingTypes.Skip(1),
                                     (previous, current) => (ComponentRegistration)ScopedComponentTakingTheOneBeforeDefinition.MakeGenericMethod(current, previous)
                                                                                                                              .Invoke(obj: null, parameters: null)!);

      static bool CanBeATypeArgument(Type type) => type is { IsGenericTypeDefinition: false, IsByRefLike: false, IsPointer: false } && type != typeof(void);
   }

   static readonly MethodInfo ScopedComponentTakingTheOneBeforeDefinition =
      typeof(ContainerCloneBenchmarks).GetMethod(nameof(ScopedComponentTakingTheOneBefore), BindingFlags.NonPublic | BindingFlags.Static)!;

   static ComponentRegistration ScopedComponentTakingTheOneBefore<TDistinguishing, TDistinguishingTheOneBefore>() =>
      Scoped.For<Component<TDistinguishing>>().CreatedBy((Component<TDistinguishingTheOneBefore> _) => new Component<TDistinguishing>());

   ///<summary>A component type of its own for each <typeparamref name="TDistinguishing"/>, so that each registration has a service type of its own.</summary>
   // ReSharper disable once UnusedTypeParameter It exists to make a distinct type for each type argument.
   sealed class Component<TDistinguishing>;
}
