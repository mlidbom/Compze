using Compze.Tests.Infrastructure.Matrix;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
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

///<summary>A tessage's failing time, how long its handling has been failing, is recorded with each failed try and carries<br/>
/// across restarts: an endpoint's next process goes on from it rather than giving the tessage its whole time to retry<br/>
/// again. So a tessage whose handling had failed for all of them when the endpoint's previous process stopped is marked failed<br/>
/// at its first failed try in the next one. The previous process is scripted through the inbox sql layer: the tessage is<br/>
/// admitted, and a failed try is recorded with a failing time of the endpoint's whole time to retry.</summary>
public class Given_a_domain_database_remembering_an_inbox_tessage_retried_until_its_retry_policy_gave_up : UniversalTestBase
{
   static readonly EndpointId PreviousSendersPeerEndpointId = new(Guid.Parse("5E1C7A93-2B64-4F08-9D35-C1A7B48E260F"));
   static readonly TimeSpan TheEndpointsMaxTimeToRetry = TimeSpan.FromMinutes(1);

   readonly TestingEndpointHost _host;
   readonly ExactlyOnceEndpoint _restartedEndpoint;
   readonly IThreadGate _tommandHandlerThreadGate = IThreadGate.NewOpen(WaitTimeout.Seconds(30), "TommandHandlerThreadGate");
   EndpointHandlingFailure _handlingFailure = null!;

   public Given_a_domain_database_remembering_an_inbox_tessage_retried_until_its_retry_policy_gave_up()
   {
      _host = CurrentTestsEndpointHost.Create();
      _restartedEndpoint = _host.RegisterEndpoint(new RestartedEndpointDeclaration(this));
   }

   class RestartedEndpointDeclaration : ExactlyOnceEndpointDeclaration<RestartedEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Restarted";
      public static EndpointId Id => new(Guid.Parse("C03B5D86-9E21-4A7F-B8D4-6F12E07A93C5"));

      readonly Given_a_domain_database_remembering_an_inbox_tessage_retried_until_its_retry_policy_gave_up _specification;
      internal RestartedEndpointDeclaration(Given_a_domain_database_remembering_an_inbox_tessage_retried_until_its_retry_policy_gave_up specification) => _specification = specification;

      protected override RetryPolicy RetryPolicy => RetryPolicy.GiveUpAfter(TheEndpointsMaxTimeToRetry);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingInternalSpecificationTypeMappings();

      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand(async (MyExactlyOnceTommandWhoseHandlerKeepsFailing _) =>
          {
             await _specification._tommandHandlerThreadGate.AwaitPassThroughAsync();
             throw new IntentionalHandlerFailureException();
          });
   }

   protected override async Task InitializeAsyncInternal()
   {
      var inbox = _restartedEndpoint.ServiceLocator.Resolve<ITessagingSqlLayer.IInboxSqlLayer>();
      await inbox.InitAsync();

      var tommand = new MyExactlyOnceTommandWhoseHandlerKeepsFailing();
      var serializedTommand = _restartedEndpoint.ServiceLocator.Resolve<TessagingSerializer>().SerializeTessage(tommand);
      var tommandTypeId = _restartedEndpoint.ServiceLocator.Resolve<ITypeMap>().GetId(tommand.GetType());

      var position = new DeliveryStreamPosition(PreviousSendersPeerEndpointId, sequenceNumber: 1, predecessorSequenceNumber: 0);
      var batch = new InboxBatch([(tommand.Id, tommandTypeId, serializedTommand, position)]);
      (await inbox.AdmitAsync(batch)).NewTessages.Must().Be(1);
      (await inbox.RecordFailedHandlingAttemptAsync(tommand.Id, exceptionStackTrace: "", exceptionMessage: "The previous process's last failed try", exceptionType: "", failingDuration: TheEndpointsMaxTimeToRetry, CancellationToken.None))
        .Must().Be(1);

      await _host.StartAsync();
      _handlingFailure = await _host.AwaitHandlingFailureAsync<MyExactlyOnceTommandWhoseHandlerKeepsFailing>();
      await _host.DisposeAsync();
   }

   //Were the failing time not carried across the restart, the endpoint would make three tries at once, and then wait to try again.
   [PCT] public void the_endpoint_marks_the_tessage_failed_at_its_first_failed_try() => _tommandHandlerThreadGate.Passed.Must().Be(1);
   [PCT] public void the_tessage_is_marked_failed_with_the_handlers_failure() => _handlingFailure.Exception.GetType().Name.Must().Be(nameof(IntentionalHandlerFailureException));

   class IntentionalHandlerFailureException() : Exception("Intentional failure of the tommand's handler");
}

public class MyExactlyOnceTommandWhoseHandlerKeepsFailing : Remotable.ExactlyOnce.Tommand;
