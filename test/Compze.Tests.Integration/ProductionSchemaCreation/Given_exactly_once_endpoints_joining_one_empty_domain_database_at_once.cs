using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Internals.Testing;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tests.Integration.ProductionSchemaCreation;

///<summary>Four exactly-once endpoints joining one empty domain database, in a host whose start starts them all at once. Each<br/>
/// creates its schema as it starts, from a container of its own, as endpoints in processes of their own would: all four create the<br/>
/// domain-level tables, the endpoint catalog's, the type-id interner's, the tevent store's and the document db's, at the same time,<br/>
/// and the lock the schema creation takes in the database lets one create at a time. Each also creates the tables named after it.</summary>
public class Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once : UniversalTestBase
{
   const string DomainDatabaseName = "DatabaseJoinedAtOnce";

   readonly TestingEndpointHost _host = CurrentTestsEndpointHost.Create();
   readonly IThreadGate _receiverHandlerGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "ReceiverHandler");
   readonly IReadOnlyList<ExactlyOnceEndpoint> _senders;

   public Given_exactly_once_endpoints_joining_one_empty_domain_database_at_once()
   {
      _host.RegisterEndpoint(new ReceiverDeclaration(_receiverHandlerGate), new EnvironmentJoiningTheSharedDomainDatabase(_host.Environment));
      _senders =
      [
         _host.RegisterEndpoint(new FirstSenderDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_host.Environment)),
         _host.RegisterEndpoint(new SecondSenderDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_host.Environment)),
         _host.RegisterEndpoint(new ThirdSenderDeclaration(), new EnvironmentJoiningTheSharedDomainDatabase(_host.Environment))
      ];
   }

   protected override async Task InitializeAsyncInternal() => await _host.StartAsync();

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task the_receiver_handles_an_exactly_once_tommand_from_each_sender()
   {
      foreach(var sender in _senders) await sender.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new TommandToTheReceiver());

      await _receiverHandlerGate.AwaitPassedThroughCountEqualToAsync(_senders.Count, timeout: WaitTimeout.Seconds(15));
   }

   ///<summary>The endpoint that handles <see cref="TommandToTheReceiver"/>, which each sender sends it.</summary>
   class ReceiverDeclaration : ExactlyOnceEndpointDeclaration<ReceiverDeclaration>, IEndpointIdentity
   {
      public static string Name => "Receiver";
      public static EndpointId Id { get; } = new(Guid.Parse("FD1EEBA5-176B-487C-80A6-843A374C0C82"));

      readonly IThreadGate _handlerGate;
      internal ReceiverDeclaration(IThreadGate handlerGate) => _handlerGate = handlerGate;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((TommandToTheReceiver _) => _handlerGate.AwaitPassThroughAsync());
   }

   ///<summary>An endpoint that only sends: each of its subclasses is an endpoint of its own.</summary>
   abstract class SenderDeclaration<TIdentity> : ExactlyOnceEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireIntegrationTestTypeMappings();
   }

   class FirstSenderDeclaration : SenderDeclaration<FirstSenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "FirstSender";
      public static EndpointId Id { get; } = new(Guid.Parse("5CDDDB94-BCAB-496C-B88B-06B6886A085A"));
   }

   class SecondSenderDeclaration : SenderDeclaration<SecondSenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "SecondSender";
      public static EndpointId Id { get; } = new(Guid.Parse("4195716D-0FA0-47C4-9FD2-775A3ACFC233"));
   }

   class ThirdSenderDeclaration : SenderDeclaration<ThirdSenderDeclaration>, IEndpointIdentity
   {
      public static string Name => "ThirdSender";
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

   public class TommandToTheReceiver : Remotable.ExactlyOnce.Tommand;
}
