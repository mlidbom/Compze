using Compze.Abstractions;
using Compze.DbPool;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Teventive.TaggregateStores;
using Compze.Teventive.TeventStore.Wiring;
using Compze.Tests.Common;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.ProductionSchemaCreation;

///<summary>Four exactly-once endpoints joining one empty domain database, each in a host of its own, as each in a process of its<br/>
/// own, and the four hosts started at once. Each endpoint creates its schema as it starts: all four create the domain-level<br/>
/// tables, the endpoint catalog's, the type-id interner's, the tevent store's and the document db's, at the same time, and the<br/>
/// lock the schema creation takes in the database lets one create at a time. Each also creates the tables named after it.</summary>
///<remarks>With the lock taken out of the schema creation, this failed in each of five runs on PostgreSQL, with a duplicate key<br/>
/// in <c>pg_class</c>, and passed all five on MySQL and SQL Server (2026-12-04). One host would not do: its start starts its<br/>
/// endpoints one after the other, as far as their schema creation goes, which runs synchronously in each endpoint's start. Four<br/>
/// endpoints of one host passed without the lock on all three servers, five times each.</remarks>
public class Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once : UniversalTestBase
{
   const string DomainDatabaseName = "DatabaseJoinedAtOnce";

   ///<summary>Holds the DbPool, so that every host reserves the one domain database by its name.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                   ._mutate(it => it.Registrar.CurrentTestsDbPoolIfNotCloneContainer(TestDatabaseSchemas.CreatedByTheirUsers))
                                                                   .Build();

   readonly IReadOnlyList<TestingEndpointHost> _hosts;
   readonly IReadOnlyList<ExactlyOnceEndpoint> _endpoints;

   public Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once()
   {
      _hosts = [..Enumerable.Range(0, 4).Select(_ => CurrentTestsEndpointHost.Create(_rootContainer))];
      _endpoints =
      [
         _hosts[0].RegisterEndpoint(new FirstJoinerDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_hosts[0].Environment)),
         _hosts[1].RegisterEndpoint(new SecondJoinerDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_hosts[1].Environment)),
         _hosts[2].RegisterEndpoint(new ThirdJoinerDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_hosts[2].Environment)),
         _hosts[3].RegisterEndpoint(new FourthJoinerDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_hosts[3].Environment))
      ];
   }

   ///<summary>Starts each host on a thread-pool thread, so that their starts run at once, as those of four processes do.</summary>
   protected override async Task InitializeAsyncInternal() => await Task.WhenAll(_hosts.Select(host => Task.Run(() => host.StartAsync())));

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var host in _hosts) await host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public void the_tevent_store_they_share_holds_the_user_each_registered()
   {
      var userIds = _endpoints.Select(endpoint => endpoint.ServiceLocator.Resolve<IScopeFactory>().ExecuteUnitOfWork(unitOfWork =>
      {
         var userId = EntityId.New();
         CQRS.User.Register(unitOfWork.TaggregateStoreUpdater(), $"{userId}@example.com", "password", userId);
         return userId;
      })).ToList();

      _endpoints[0].ServiceLocator.Resolve<IScopeFactory>()
                   .ExecuteUnitOfWork(unitOfWork => userIds.Select(it => unitOfWork.Resolve<ITaggregateStoreReader>().Get<CQRS.User>(it).Email).ToList())
                   .Must().SequenceEqual(userIds.Select(it => $"{it}@example.com"));
   }

   ///<summary>An endpoint that keeps users in the tevent store of the shared domain database: each of its subclasses is an endpoint<br/>
   /// of its own.</summary>
   abstract class JoinerDeclaration<TIdentity> : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void Declare(ExactlyOnceEndpointBuilder endpoint) => endpoint.Registrar.TeventStore(store => store.Taggregate<CQRS.User>());
   }

   class FirstJoinerDeclaration : JoinerDeclaration<FirstJoinerDeclaration>, IEndpointIdentity
   {
      public static string Name => "FirstJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("FD1EEBA5-176B-487C-80A6-843A374C0C82"));
   }

   class SecondJoinerDeclaration : JoinerDeclaration<SecondJoinerDeclaration>, IEndpointIdentity
   {
      public static string Name => "SecondJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("5CDDDB94-BCAB-496C-B88B-06B6886A085A"));
   }

   class ThirdJoinerDeclaration : JoinerDeclaration<ThirdJoinerDeclaration>, IEndpointIdentity
   {
      public static string Name => "ThirdJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("4195716D-0FA0-47C4-9FD2-775A3ACFC233"));
   }

   class FourthJoinerDeclaration : JoinerDeclaration<FourthJoinerDeclaration>, IEndpointIdentity
   {
      public static string Name => "FourthJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("A00C38D2-D036-4FD9-9D80-A861305AEDE5"));
   }

   ///<summary>The host's environment, except that the endpoint joins the domain database the four share (<see cref="DomainDatabaseName"/>)<br/>
   /// instead of one of its own.</summary>
   class EnvironmentJoiningTheSharedDomainDatabase : IEndpointEnvironment
   {
      readonly IEndpointEnvironment _environment;
      internal EnvironmentJoiningTheSharedDomainDatabase(IEndpointEnvironment environment) => _environment = environment;

      public void Configure(EndpointBuilder endpointBuilder) => _environment.Configure(endpointBuilder);

      public void ConfigureDomainDatabase(ExactlyOnceEndpointBuilder endpointBuilder) =>
         endpointBuilder.ConfigurePersistence(registrar => registrar.CurrentTestsEndpointPersistence(connectionStringName: DomainDatabaseName));
   }
}
