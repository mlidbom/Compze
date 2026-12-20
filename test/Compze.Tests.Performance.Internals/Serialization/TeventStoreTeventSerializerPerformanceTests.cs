using Compze.DependencyInjection;
using Compze.SystemBX;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Internals.Testing;
using Compze.Internals.Testing.Performance;
using Compze.Tests.Common.Wiring;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.DependencyInjection.Abstractions;
using Compze.Teventive.Taggregates.BaseClasses;
using Compze.Teventive.TeventStore._internal;

namespace Compze.Tests.Performance.Internals.Serialization;

public class TeventStoreTeventSerializerPerformanceTests : UniversalTestBase
{
   readonly IDependencyInjectionContainer _container;
   readonly TeventStoreSerializer _teventSerializer;

   public TeventStoreTeventSerializerPerformanceTests()
   {
      var builder = TestEnv.DIContainer.CreateWithCurrentTestsPluggableComponents();
      builder.Registrar.TypeIdentifierMapper(registrar => registrar.RequirePerformanceTestTypeMappings());
      TeventStoreSerializer.RegisterWith(builder.Registrar);
      _container = builder.Build();
      _teventSerializer = _container.RootResolver.Resolve<TeventStoreSerializer>();
   }

   protected override void DisposeInternal() => _container.Dispose();

   [PCT] public void Should_roundtrip_simple_tevent_1000_times_in_50_milliseconds()
   {
      var wrappedTevent = new TaggregateTevent<TestTevent>(new TestTevent(test1: "Test1", test2: "Test2"));

      //Warmup
      _teventSerializer.Deserialize(typeof(TaggregateTevent<TestTevent>), _teventSerializer.Serialize(wrappedTevent));

      TimeAsserter.Execute(
         () =>
         {
            var teventJson = _teventSerializer.Serialize(wrappedTevent);
            _teventSerializer.Deserialize(typeof(TaggregateTevent<TestTevent>), teventJson);
         },
         iterations: 1000,
         maxTotal: 50.Milliseconds()
      );
   }
}
