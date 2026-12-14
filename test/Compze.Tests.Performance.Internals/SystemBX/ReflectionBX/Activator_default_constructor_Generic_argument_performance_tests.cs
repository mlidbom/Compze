using Compze.Internals.Testing;
using Compze.Internals.Testing.Performance;
using Compze.Tests.Infrastructure;
using Compze.Internals.SystemBX;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Must;

using Compze.xUnitBDD;
using JetBrains.Annotations;

#pragma warning disable CA1806 // Do not ignore method results

namespace Compze.Tests.Performance.Internals.SystemBX.ReflectionBX;

public class Activator_default_constructor_Generic_argument_performance_tests : UniversalTestBase
{
   [UsedImplicitly] class Simple;

   [XF] public void Can_construct_instance() => Constructor.For<Simple>.DefaultConstructor.Instance().Must().NotBeNull();

   [XF] public void Constructs_1_000_000_instances_within_50_percent_of_default_constructor_time()
   {
      var constructions = 1_000_000.EnvDivide(instrumented:4.7);

      //warmup
      StopwatchBX.TimeExecution(DefaultConstructor, constructions);
      StopwatchBX.TimeExecution(DynamicModuleConstruct, constructions);


      var defaultConstructor = StopwatchBX.TimeExecution(DefaultConstructor, constructions).Total;
      var maxTime = defaultConstructor.MultiplyBy(1.50).EnvMultiply(unoptimized:1.3);
      TimeAsserter.Execute(DynamicModuleConstruct, constructions, maxTotal: maxTime);
   }

   [XF] public void Constructs_1_000_000_instances_50_percent_faster_than_via_new_constraint_constructor_time()
   {
      var constructions = 1_000_000.EnvDivide(instrumented:10);

      //warmup
      StopwatchBX.TimeExecution(NewConstraint, constructions);
      StopwatchBX.TimeExecution(DynamicModuleConstruct, constructions);


      var defaultConstructor = StopwatchBX.TimeExecution(NewConstraint, constructions).Total;
      var maxTime = defaultConstructor.DivideBy(1.5);
      TimeAsserter.Execute(DynamicModuleConstruct, constructions, maxTotal: maxTime.EnvMultiply(instrumented: 4, unoptimized:1.3));
   }

   [XF] public void Constructs_1_000_000_instances_50_percent_times_faster_than_via_activator_CreateInstance()
   {
      var constructions = 1_000_000.EnvDivide(instrumented:10);

      //warmup
      StopwatchBX.TimeExecution(ActivatorCreateInstance, constructions);
      StopwatchBX.TimeExecution(DynamicModuleConstruct, constructions);


      var activatorCreateInstanceTime = StopwatchBX.TimeExecution(ActivatorCreateInstance, constructions).Total;
      var maxTime = activatorCreateInstanceTime.DivideBy(1.5).EnvMultiply(instrumented: 4.2, unoptimized:1.3);
      TimeAsserter.Execute(DynamicModuleConstruct, constructions, maxTotal: maxTime);
   }

   static void DynamicModuleConstruct() => Constructor.For<Simple>.DefaultConstructor.Instance();

   // ReSharper disable once ObjectCreationAsStatement
   static void DefaultConstructor() => FakeActivator.CreateWithDefaultConstructor();

   static void ActivatorCreateInstance() => FakeActivator.CreateUsingActivatorCreateInstance();

   static void NewConstraint() => ActivateViaNewConstraint<Simple>.Create();

   static class FakeActivator
   {
      // ReSharper disable once ObjectCreationAsStatement
      internal static void CreateWithDefaultConstructor() => new Simple();
      internal static void CreateUsingActivatorCreateInstance() => Activator.CreateInstance(typeof(Simple), nonPublic: true);
   }

   static class ActivateViaNewConstraint<TInstance> where TInstance : new()
   {
      // ReSharper disable once ObjectCreationAsStatement
      internal static void Create() => new TInstance();
   }
}
