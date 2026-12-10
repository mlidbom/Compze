using Compze.DocumentDb.Wiring;
using Compze.Tests.Infrastructure.Matrix;
using static Compze.Hosting.Testing.Wiring.DummyConfigurationParameterProviderRegistrar;
using Compze.Tessaging.Engine;
using Compze.DependencyInjection.Abstractions;
using Compze.Underscore;
using Compze.Tessaging.Engine.Wiring;
using Compze.Teventive.TeventStore.Wiring;
using JetBrains.Annotations;

namespace Compze.Tests.Common.Wiring;

///<summary>Container wiring for the combined test suite, whose endpoints and containers use both Tessaging and Typermedia and the full persistence stack.</summary>
public static class CombinedTestingContainers
{
   ///<summary>Registers everything a standalone test container needs of the current test's pluggable components: both transports and the document db and tevent store SQL layers, against a unique throwaway database.</summary>
   public static IComponentRegistrar CurrentTestsPluggableComponents(this IComponentRegistrar register) =>
      register.CurrentTestsPluggableComponents(Guid.NewGuid().ToString());

   ///<summary>Registers everything a standalone test container needs of the current test's pluggable components: the endpoint transport and the document db and tevent store SQL layers.<br/>
   /// (Each communication style's feature registers its own transport client and request handling on top of the endpoint transport.)</summary>
   public static IComponentRegistrar CurrentTestsPluggableComponents(this IComponentRegistrar register, string connectionStringName) =>
      register.CurrentTestsEndpointTransport()
              .CurrentTestsStandaloneStorage(connectionStringName);

   ///<summary>A builder of a container with the current test's pluggable components, on the test database pool that<br/>
   /// <paramref name="selectTheDbPool"/> registers first, such as <see cref="MatrixDbPoolRegistrations.CurrentTestsDbPoolWithOneConnectionPerDatabase"/>,<br/>
   /// or on the current test's default pool when it's null.</summary>
   public static IContainerBuilder CreateWithCurrentTestsPluggableComponents(this DIContainer @this, Action<IComponentRegistrar>? selectTheDbPool = null) =>
      @this.CreateTestingContainerBuilder()
           ._mutate(it =>
            {
               selectTheDbPool?.Invoke(it.Registrar);
               it.Registrar.CurrentTestsPluggableComponents();
            });

   ///<summary>A container with a LocalTessagingEngine and what <paramref name="setup"/> registers, on the current test's pluggable components and<br/>
   /// the test database pool <paramref name="selectTheDbPool"/> selects: see <see cref="CreateWithCurrentTestsPluggableComponents"/>.</summary>
   public static IDependencyInjectionContainer CreateContainerForTesting(this DIContainer @this, Action<IComponentRegistrar> declareRequiredDomainTypeMappings, [InstantHandle] Action<IComponentRegistrar> setup, Action<ILocalTessagingEngineBuilder>? composeEngine = null, Action<IComponentRegistrar>? selectTheDbPool = null)
   {
      var builder = @this.CreateWithCurrentTestsPluggableComponents(selectTheDbPool);
      builder.Registrar
               .TypeIdentifierMapper(declareRequiredDomainTypeMappings)
               .DummyConfigurationParameterProvider()
               .LocalTessagingEngine(composeEngine ?? (_ => {}));
      setup(builder.Registrar);

      return builder.Build();
   }

   ///<summary>A container with a document db, a tevent store keeping the classes <paramref name="declareTeventStoreTaggregates"/> declares, and a<br/>
   /// LocalTessagingEngine, on the current test's pluggable components and the test database pool <paramref name="selectTheDbPool"/> selects:<br/>
   /// see <see cref="CreateWithCurrentTestsPluggableComponents"/>.</summary>
   public static IDependencyInjectionContainer SetupTestingContainer(this DIContainer @this, Action<IComponentRegistrar> declareRequiredDomainTypeMappings, [InstantHandle] Action<IComponentRegistrar>? configureContainer = null, Action<ILocalTessagingEngineBuilder>? composeEngine = null, Action<TeventStoreBuilder>? declareTeventStoreTaggregates = null, Action<IComponentRegistrar>? selectTheDbPool = null) =>
      @this.CreateContainerForTesting(declareRequiredDomainTypeMappings, register =>
      {
         register.DocumentDb();
         register.TeventStore(declareTeventStoreTaggregates);
         configureContainer?.Invoke(register);
      }, composeEngine, selectTheDbPool);
}
