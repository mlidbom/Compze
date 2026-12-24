using Compze.DocumentDb.Wiring;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Engine;
using Compze.DependencyInjection.Abstractions;
using Compze.Underscore;
using Compze.Tessaging.Engine.Wiring;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Common.Matrix;
using Compze.Teventive.TeventStore.Wiring;
using JetBrains.Annotations;

namespace Compze.Tests.Common.Wiring;

///<summary>Container wiring for the combined test suite, whose endpoints and containers use both Tessaging and Typermedia and the full persistence stack.</summary>
public static class CombinedTestingContainers
{
   ///<summary>Registers everything a standalone test container needs of the current test's pluggable components: the endpoint transport and the document db and tevent store SQL layers.<br/>
   /// (Each communication style's feature registers its own transport client and request handling on top of the endpoint transport.)</summary>
   public static IComponentRegistrar RegisterMatrixComponents(this IComponentRegistrar register, string connectionStringName) =>
      register.RegisterMatrixEndpointTransport()
              .RegisterMatrixStandaloneStorage(connectionStringName);

   ///<summary>A builder of a container with the current test's pluggable components, on the test database pool that<br/>
   /// <paramref name="selectDbPool"/> registers first, such as <see cref="MatrixDbPoolRegistrations.RegisterSingleConnectionMatrixDbPool"/>,<br/>
   /// or on the current test's default pool when it's null. Its domain database is <paramref name="databaseName"/> of the pool, for a<br/>
   /// specification that reaches the database itself, or one of a name of its own when it's null.</summary>
   public static IContainerBuilder CreateMatrixContainerBuilder(this DIContainer @this, Action<IComponentRegistrar>? selectDbPool = null, string? databaseName = null) =>
      @this.CreateTestingContainerBuilder()
           ._mutate(it =>
            {
               selectDbPool?.Invoke(it.Registrar);
               it.Registrar.RegisterMatrixComponents(databaseName ?? Guid.NewGuid().ToString());
            });

   ///<summary>A container with a LocalTessagingEngine and what <paramref name="setup"/> registers, on the current test's pluggable components,<br/>
   /// the test database pool <paramref name="selectDbPool"/> selects and the domain database <paramref name="databaseName"/>: see<br/>
   /// <see cref="CreateMatrixContainerBuilder"/>.</summary>
   public static IDependencyInjectionContainer CreateContainerForTesting(this DIContainer @this, Action<IComponentRegistrar> declareRequiredDomainTypeMappings, [InstantHandle] Action<IComponentRegistrar> setup, Action<ILocalTessagingEngineBuilder>? composeEngine = null, Action<IComponentRegistrar>? selectDbPool = null, string? databaseName = null)
   {
      var builder = @this.CreateMatrixContainerBuilder(selectDbPool, databaseName);
      builder.Registrar
               .TypeIdentifierMapper(declareRequiredDomainTypeMappings)
               .LocalTessagingEngine(composeEngine ?? (_ => {}));
      setup(builder.Registrar);

      return builder.Build();
   }

   ///<summary>A container with a document db, a tevent store persisting the classes <paramref name="declareTeventStoreTaggregates"/> declares, and a<br/>
   /// LocalTessagingEngine, on the current test's pluggable components, the test database pool <paramref name="selectDbPool"/> selects and<br/>
   /// the domain database <paramref name="databaseName"/>: see <see cref="CreateMatrixContainerBuilder"/>.</summary>
   public static IDependencyInjectionContainer SetupTestingContainer(this DIContainer @this, Action<IComponentRegistrar> declareRequiredDomainTypeMappings, [InstantHandle] Action<IComponentRegistrar>? configureContainer = null, Action<ILocalTessagingEngineBuilder>? composeEngine = null, Action<TeventStoreBuilder>? declareTeventStoreTaggregates = null, Action<IComponentRegistrar>? selectDbPool = null, string? databaseName = null) =>
      @this.CreateContainerForTesting(declareRequiredDomainTypeMappings, register =>
      {
         register.DocumentDb();
         register.TeventStore(declareTeventStoreTaggregates);
         configureContainer?.Invoke(register);
      }, composeEngine, selectDbPool, databaseName);
}
