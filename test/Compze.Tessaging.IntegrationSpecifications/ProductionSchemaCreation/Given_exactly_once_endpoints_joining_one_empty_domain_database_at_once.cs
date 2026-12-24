using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.Sql.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.IntegrationSpecifications.ProductionSchemaCreation;

///<summary>Four exactly-once endpoints joining one empty domain database, each in a host of its own, as each in a process of its<br/>
/// own, and the four hosts started at once. Each endpoint creates its schema as it starts: all four create the domain-level<br/>
/// tables, the endpoint catalog's and the type-id interner's, at the same time, and the<br/>
/// lock the schema creation takes in the database lets one create at a time. Each also creates the tables named after it.</summary>
public class Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once : UniversalTestBase
{
   const string DomainDatabaseName = "DatabaseJoinedAtOnce";

   ///<summary>Holds the DbPool, so that every host reserves the one domain database by its name.</summary>
   readonly IDependencyInjectionContainer _rootContainer = TestEnv.DIContainer.CreateTestingContainerBuilder()
                                                                   ._mutate(it => it.Registrar.RegisterMatrixDbPoolIfNeeded(TestDatabaseSchemas.CreatedByUsers))
                                                                   .Build();

   readonly IThreadGate _handlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "JoinerHandler");
   readonly IReadOnlyList<TestingEndpointHost> _hosts;
   readonly IReadOnlyList<ExactlyOnceEndpoint> _endpoints;

   public Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once()
   {
      _hosts = [..Enumerable.Range(0, 4).Select(_ => MatrixEndpointHost.Create(_rootContainer))];
      _endpoints =
      [
         _hosts[0].RegisterEndpoint(new FirstJoinerDeclaration(_handlerGate), new NamedDomainDatabaseEnvironment(_hosts[0].Environment, DomainDatabaseName)),
         _hosts[1].RegisterEndpoint(new SecondJoinerDeclaration(_handlerGate), new NamedDomainDatabaseEnvironment(_hosts[1].Environment, DomainDatabaseName)),
         _hosts[2].RegisterEndpoint(new ThirdJoinerDeclaration(_handlerGate), new NamedDomainDatabaseEnvironment(_hosts[2].Environment, DomainDatabaseName)),
         _hosts[3].RegisterEndpoint(new FourthJoinerDeclaration(_handlerGate), new NamedDomainDatabaseEnvironment(_hosts[3].Environment, DomainDatabaseName))
      ];
   }

   ///<summary>Starts each host on a thread-pool thread, so that their starts run at once, as those of four processes do.</summary>
   protected override async Task InitializeAsyncInternal() => await Task.WhenAll(_hosts.Select(host => Task.Run(() => host.StartAsync())));

   protected override async Task DisposeAsyncInternal()
   {
      foreach(var host in _hosts) await host.DisposeAsync();
      await _rootContainer.DisposeAsync();
   }

   [PCT] public async Task each_handles_a_tommand_it_sends_itself()
   {
      foreach(var endpoint in _endpoints) await endpoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new JoinerTommand());
      await _handlerGate.AwaitPassedThroughCountEqualToAsync(_endpoints.Count, timeout: WaitTimeout.Seconds(15));
   }

   ///<summary>An endpoint on the shared domain database that handles a tommand it sends itself: each of its subclasses is an endpoint of its own.</summary>
   abstract class JoinerDeclaration<TIdentity>(IThreadGate handlerGate) : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      readonly IThreadGate _handlerGate = handlerGate;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((JoinerTommand _) => _handlerGate.AwaitPassThroughAsync());
   }

   class FirstJoinerDeclaration(IThreadGate handlerGate) : JoinerDeclaration<FirstJoinerDeclaration>(handlerGate), IEndpointIdentity
   {
      public static string Name => "FirstJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("25E7C876-AD22-459D-870C-9BF9928AF4C0"));
   }

   class SecondJoinerDeclaration(IThreadGate handlerGate) : JoinerDeclaration<SecondJoinerDeclaration>(handlerGate), IEndpointIdentity
   {
      public static string Name => "SecondJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("004BF606-0921-4ACA-8963-CF0909B5F1F0"));
   }

   class ThirdJoinerDeclaration(IThreadGate handlerGate) : JoinerDeclaration<ThirdJoinerDeclaration>(handlerGate), IEndpointIdentity
   {
      public static string Name => "ThirdJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("2F76A1F4-CF79-4672-B781-C5CC6745D25C"));
   }

   class FourthJoinerDeclaration(IThreadGate handlerGate) : JoinerDeclaration<FourthJoinerDeclaration>(handlerGate), IEndpointIdentity
   {
      public static string Name => "FourthJoiner";
      public static EndpointId Id { get; } = new(Guid.Parse("99D945C2-1D9A-4045-A15A-B349D790FFCB"));
   }

   public class JoinerTommand : Remotable.ExactlyOnce.Tommand;
}
