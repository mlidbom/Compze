using Compze.DependencyInjection.Abstractions;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;

namespace Compze.Tessaging.Tests.Infrastructure.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;

public abstract partial class EndpointHostTestBase
{
   ///<summary>The Backend endpoint: a gated handler of every tessage kind, so specs<br/>
   /// script timing through the fixture's thread gates. Identity fixed, not generated: an endpoint retains its identity — and<br/>
   /// thereby its pooled database — across host rebuilds, which is what lets specs script an endpoint's restart.</summary>
   protected class BackendEndpointDeclaration : ExactlyOnceEndpointDeclaration<BackendEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Backend";
      public static EndpointId Id => new(Guid.Parse("DDD0A67C-D2A2-4197-9AF8-38B6AEDF8FA6"));

      readonly EndpointHostTestBase _fixture;
      internal BackendEndpointDeclaration(EndpointHostTestBase fixture) => _fixture = fixture;

      //Short deliberately: every send these specs expect to succeed binds instantly (a live handler or the only known handler),
      //so the only sends that wait are the ones checking handler availability timeouts - which would otherwise wait out
      //the 30s default. Specs that need a wait to SUCCEED compose their own endpoints with a longer timeout.
      protected override TimeSpan? HandlerAvailabilityTimeout => TimeSpan.FromMilliseconds(500);

      //Marked failed at the first failure: the specifications that make this endpoint's exactly-once handlers throw pin how
      //a tessage marked failed surfaces through the testing host, and none of them expects a later handling attempt to succeed. The
      //retries themselves are specified in Compze.Tessaging.Specifications.
      protected override RetryPolicy? RetryPolicy => RetryPolicy.GiveUpAfter(TimeSpan.Zero);

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingTestTypeMappings();

      //The handlers the endpoint's inbox runs pass their gates asynchronously, without blocking a thread while a gate is closed.
      protected override void RegisterExactlyOnceTommandHandlers(IExactlyOnceTommandHandlerRegistrar handle) => handle
         .ForTommand((MyExactlyOnceTommand _) => _fixture.BackendExactlyOnceTommandHandlerThreadGate.AwaitPassThroughAsync());

      protected override void RegisterExactlyOnceTeventHandlers(IExactlyOnceTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyPaymentTevent.Received _) => _fixture.MyExactlyOnceTeventLocalHandlerThreadGate.AwaitPassThroughAsync());

      protected override void RegisterBestEffortTeventHandlers(IBestEffortTeventHandlerRegistrar handle) => handle
         .ForTevent((IMyPriceTevent.Quoted _) => _fixture.MyBestEffortTeventLocalHandlerThreadGate.AwaitPassThrough());

      protected override void RegisterTypermediaTommandHandlers(ITypermediaTommandHandlerRegistrar handle) => handle
         .ForTommand(async (MyReceivePaymentTommand _, IUnitOfWorkTeventPublisher publisher) =>
          {
             await _fixture.MyReceivePaymentTommandHandlerThreadGate.AwaitPassThroughAsync();
             await publisher.PublishAsync(new MyShopTevent<MyExactlyOnceTevent>(new MyExactlyOnceTevent()));
          })
         .ForTommand((MyAtMostOnceTypermediaTommandWithResult _) =>
          {
             _fixture.TommandHandlerWithResultThreadGate.AwaitPassThrough();
             return new MyTommandResult();
          });

      //Tueries wait at a closed gate without blocking a thread per tuery.
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle
         .ForTuery(async (MyTuery _) =>
          {
             await _fixture.TueryHandlerThreadGate.AwaitPassThroughAsync();
             return new MyTueryResult();
          });

      //Observation - the transaction-ignoring subscription kind: the Backend's own locally published tevents are queued for
      //this observer when their publishing unit of work commits, and dispatched off-thread.
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe
         .ForTevent((IMyPaymentTevent.Received _) => _fixture.MyExactlyOnceTeventBackendObserverThreadGate.AwaitPassThrough());
   }
}
