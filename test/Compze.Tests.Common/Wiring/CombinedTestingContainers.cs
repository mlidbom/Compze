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
   ///<summary>Registers everything a combined Tessaging+Typermedia test endpoint needs of the current test's pluggable components: both transports and the full SQL persistence stack, against a unique throwaway database.</summary>
   public static IComponentRegistrar CurrentTestsPluggableComponents(this IComponentRegistrar register) =>
      register.CurrentTestsPluggableComponents(Guid.NewGuid().ToString());

   ///<summary>Registers everything a combined Tessaging+Typermedia test endpoint needs of the current test's pluggable components: the endpoint transport and the full SQL persistence stack.<br/>
   /// (Each communication style's feature registers its own transport client and request handling on top of the endpoint transport.)</summary>
   public static IComponentRegistrar CurrentTestsPluggableComponents(this IComponentRegistrar register, string connectionStringName) =>
      register.CurrentTestsEndpointTransport()
              .CurrentTestsConfiguredSqlLayer(connectionStringName);

   public static IContainerBuilder CreateWithCurrentTestsPluggableComponents(this DIContainer @this) =>
      @this.CreateTestingContainerBuilder()
           ._mutate(it => it.Registrar.CurrentTestsPluggableComponents());

   public static IDependencyInjectionContainer CreateContainerForTesting(this DIContainer @this, Action<IComponentRegistrar> declareRequiredDomainTypeMappings, [InstantHandle] Action<IComponentRegistrar> setup, Action<LocalTessagingEngineBuilder>? composeEngine = null)
   {
      var builder = @this.CreateWithCurrentTestsPluggableComponents();
      builder.Registrar
               .TypeIdentifierMapper(declareRequiredDomainTypeMappings)
               .DummyConfigurationParameterProvider()
               .LocalTessagingEngine(composeEngine ?? (_ => {}));
      setup(builder.Registrar);

      return builder.Build();
   }

   ///<summary>A container with a document db, a tevent store keeping the classes <paramref name="declareTeventStoreTaggregates"/> declares, and a<br/>
   /// LocalTessagingEngine, on the current test's pluggable components.</summary>
   public static IDependencyInjectionContainer SetupTestingContainer(this DIContainer @this, Action<IComponentRegistrar> declareRequiredDomainTypeMappings, [InstantHandle] Action<IComponentRegistrar>? configureContainer = null, Action<LocalTessagingEngineBuilder>? composeEngine = null, Action<TeventStoreBuilder>? declareTeventStoreTaggregates = null) =>
      @this.CreateContainerForTesting(declareRequiredDomainTypeMappings, register =>
      {
         register.DocumentDb();
         register.TeventStore(declareTeventStoreTaggregates);
         configureContainer?.Invoke(register);
      }, composeEngine);
}
