using Compze.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Endpoints;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageBus._internal;
using Compze.Tessaging.TessageTypes;
using Compze.Tessaging._internal.SqlLayer;
using Compze.Tessaging._internal.Transport;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.InternalSpecifications;

///<summary>The inbox acknowledges a tessage to its sender at admission, so a hard crash between admission and<br/>
/// handler-commit leaves a row whose handling never finished and for which no redelivery will ever come — the sender was<br/>
/// notified of its arrival. The endpoint's next process must honor the delivery guarantee: its inbox<br/>
/// recovery scan re-enqueues every admitted but unhandled tessage at start, and the handler runs.</summary>
public class Given_a_domain_database_storing_an_admitted_but_unhandled_inbox_tessage : UniversalTestBase
{
   static readonly EndpointId CrashedSenderId = new(Guid.Parse("A93F5B27-1E60-4D84-B7C2-08D4F6E39A15"));

   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _rebornEndpoint;
   readonly IThreadGate _tommandHandlerThreadGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "TommandHandlerThreadGate");

   public Given_a_domain_database_storing_an_admitted_but_unhandled_inbox_tessage()
   {
      _host = CurrentTestsEndpointHost.Create();
      _rebornEndpoint = _host.RegisterEndpoint(new RestartedEndpointDeclaration(this));
   }

   class RestartedEndpointDeclaration : ExactlyOnceEndpointDeclaration<RestartedEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Reborn";
      public static EndpointId Id => new(Guid.Parse("6D24C9E1-8B75-4A02-9F38-52E7A1D40B96"));

      readonly Given_a_domain_database_storing_an_admitted_but_unhandled_inbox_tessage _specification;
      internal RestartedEndpointDeclaration(Given_a_domain_database_storing_an_admitted_but_unhandled_inbox_tessage specification) => _specification = specification;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((PreCrashTommand _) => _specification._tommandHandlerThreadGate.AwaitPassThroughAsync());
   }

   //The crash is scripted through the inbox sql layer: the tessage is admitted exactly as an arriving
   //delivery would be - acknowledged to its sender, registered UnHandled - and then no handler ever runs, which is
   //precisely what a process killed between admission and handler-commit leaves behind.
   protected override async Task InitializeAsyncInternal()
   {
      var inbox = _rebornEndpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await inbox.InitAsync();

      var tommand = new PreCrashTommand();
      var serializedTommand = _rebornEndpoint.ServiceLocator.Resolve<TessagingSerializer>().SerializeTessage(tommand);
      var tommandTypeId = _rebornEndpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType());

      var position = new DeliveryStreamPosition(CrashedSenderId, sequenceNumber: 1, predecessorSequenceNumber: 0);
      var batch = new InboxBatch([(tommand.Id, tommandTypeId, serializedTommand, position)]);
      (await inbox.AdmitAsync(batch)).NewTessages.Must().Be(1);
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   [PCT] public async Task the_endpoints_recovery_scan_runs_the_tessages_handler_on_start()
   {
      await _host.StartAsync();
      await _tommandHandlerThreadGate.AwaitPassedThroughCountEqualToAsync(1, timeout: WaitTimeout.Seconds(15));
   }
}

public class PreCrashTommand : Remotable.ExactlyOnce.Tommand;
