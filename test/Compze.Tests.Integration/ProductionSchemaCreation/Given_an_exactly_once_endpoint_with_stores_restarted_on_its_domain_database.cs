using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Sql.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Matrix;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.ProductionSchemaCreation;

///<summary>An exactly-once endpoint which a host started and stopped, and another host started again, as a deployment restarts its<br/>
/// processes. Before the restart, the endpoint registered a user in its tevent store and saved a dog in its document db. Each start runs<br/>
/// the endpoint's schema creation, so the second runs it over the tables the first created and the rows in them.</summary>
public class Given_an_exactly_once_endpoint_with_stores_restarted_on_its_domain_database : UniversalTestBase
{
   readonly EntityId _userId = EntityId.New();
   readonly Dog _dog = new() { Name = "Fido" };

   ///<summary>Holds the DbPool, so that the host started again reserves the endpoint the database it had.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                   ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers))
                                                                   .Build();

   TestingEndpointHost _host = null!;
   ExactlyOnceEndpoint _endpoint = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      _endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         CQRS.User.Register(unitOfWork.TaggregateStoreUpdater(), "restarted@example.com", "password", _userId);
         unitOfWork.DocumentDbUpdater().Save(_dog);
      });
      await _host.DisposeAsync();

      await StartHostAsync();
   }

   async Task StartHostAsync()
   {
      _host = MatrixStoreEndpointHost.Create(_rootContainer);
      _endpoint = _host.RegisterEndpoint(new StoringEndpointDeclaration());
      await _host.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public void the_user_it_registered_before_the_restart_is_in_its_tevent_store() =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>()
               .ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ITaggregateStoreReader>().Get<CQRS.User>(_userId).Email)
               .Must().Be("restarted@example.com");

   [PCT] public void the_dog_it_saved_before_the_restart_is_in_its_document_db() =>
      _endpoint.ServiceLocator.Resolve<IScopeFactory>()
               .ExecuteUnitOfWork(unitOfWork => unitOfWork.DocumentDbReader().Get<Dog>(_dog.Id).Name)
               .Must().Be(_dog.Name);

   ///<summary>Stores users in its tevent store and dogs in its document db.</summary>
   class StoringEndpointDeclaration : ExactlyOnceEndpointDeclaration<StoringEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Storing";
      public static EndpointId Id { get; } = new(Guid.Parse("8D032181-64B1-45A7-8802-679D5A0551F1"));

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings().DocumentDb();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new CQRS.User(dependencies)));
   }
}
