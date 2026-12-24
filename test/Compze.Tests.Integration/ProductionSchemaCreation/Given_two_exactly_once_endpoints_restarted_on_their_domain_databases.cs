using Compze.Abstractions;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.DocumentDb.Wiring;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Common.Sql.DocumentDb;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Sql.Testing;
using Compze.Tests.Common.Matrix;
using Compze.UnitOfWork;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.ProductionSchemaCreation;

///<summary>Two exactly-once endpoints, each on a domain database of its own, which a host started and stopped, and another host<br/>
/// started again, as a deployment restarts its processes. Before the restart, the first endpoint registered a user in its tevent<br/>
/// store and saved a dog in its document db. Each start runs the endpoint's schema creation, so the second runs it over the<br/>
/// tables the first created and the rows in them.</summary>
public class Given_two_exactly_once_endpoints_restarted_on_their_domain_databases : UniversalTestBase
{
   readonly EntityId _userId = EntityId.New();
   readonly Dog _dog = new() { Name = "Fido" };

   ///<summary>Holds the DbPool, so that the host started again reserves each endpoint the database it had.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                   ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers))
                                                                   .Build();

   readonly IThreadGate _secondHandlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "SecondHandler");
   readonly IThreadGate _firstReplyHandlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "FirstReplyHandler");
   TestingEndpointHost _host = null!;
   ExactlyOnceEndpoint _first = null!;
   ExactlyOnceEndpoint _second = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      _first.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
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
      _first = _host.RegisterEndpoint(new FirstEndpointDeclaration(_firstReplyHandlerGate));
      _second = _host.RegisterEndpoint(new SecondEndpointDeclaration(_secondHandlerGate));
      await _host.StartAsync();
   }

   protected override async Task DisposeAsyncInternal()
   {
      await _host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public void the_user_the_first_registered_before_the_restart_is_in_its_tevent_store() =>
      _first.ServiceLocator.Resolve<IScopeFactory>()
            .ExecuteUnitOfWork(unitOfWork => unitOfWork.Resolve<ITaggregateStoreReader>().Get<CQRS.User>(_userId).Email)
            .Must().Be("restarted@example.com");

   [PCT] public void the_dog_the_first_saved_before_the_restart_is_in_its_document_db() =>
      _first.ServiceLocator.Resolve<IScopeFactory>()
            .ExecuteUnitOfWork(unitOfWork => unitOfWork.DocumentDbReader().Get<Dog>(_dog.Id).Name)
            .Must().Be(_dog.Name);

   [PCT] public async Task a_tommand_the_first_sends_the_second_is_handled_there_and_the_reply_comes_back()
   {
      await _first.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new SecondEndpointTommand());
      await _secondHandlerGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));

      await _second.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new FirstEndpointReplyTommand());
      await _firstReplyHandlerGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
   }

   ///<summary>Stores users in its tevent store and dogs in its document db, and handles <see cref="FirstEndpointReplyTommand"/>.</summary>
   class FirstEndpointDeclaration : ExactlyOnceEndpointDeclaration<FirstEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "First";
      public static EndpointId Id { get; } = new(Guid.Parse("8D032181-64B1-45A7-8802-679D5A0551F1"));

      readonly IThreadGate _replyHandlerGate;
      internal FirstEndpointDeclaration(IThreadGate replyHandlerGate) => _replyHandlerGate = replyHandlerGate;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings().DocumentDb();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((FirstEndpointReplyTommand _) => _replyHandlerGate.AwaitPassThroughAsync());

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate(dependencies => new CQRS.User(dependencies)));
   }

   ///<summary>Handles <see cref="SecondEndpointTommand"/>.</summary>
   class SecondEndpointDeclaration : ExactlyOnceEndpointDeclaration<SecondEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Second";
      public static EndpointId Id { get; } = new(Guid.Parse("01956BBC-59F4-421C-A7C9-7D364F1404B7"));

      readonly IThreadGate _handlerGate;
      internal SecondEndpointDeclaration(IThreadGate handlerGate) => _handlerGate = handlerGate;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((SecondEndpointTommand _) => _handlerGate.AwaitPassThroughAsync());
   }

   public class SecondEndpointTommand : Remotable.ExactlyOnce.Tommand;

   public class FirstEndpointReplyTommand : Remotable.ExactlyOnce.Tommand;
}
