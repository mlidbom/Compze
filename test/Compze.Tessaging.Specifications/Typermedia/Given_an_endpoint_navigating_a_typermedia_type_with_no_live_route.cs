using Compze.Tests.Infrastructure.Matrix;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.Exceptions;
using Compze.DependencyInjection.Abstractions;
using Compze.Threading.Tasks;
using Compze.Must;
using Compze.DependencyInjection;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>The patience-exhausted half of waiting sends: the no-handler failure is never thrown immediately — the send first<br/>
/// waits out the endpoint's handler-availability patience — and when it throws, the message names a type nothing this endpoint<br/>
/// has ever met serves as a probable deployment or configuration error (see <c>src/Compze.Tessaging/dev_docs/peers.md</c>).<br/>
/// The known-but-down half is an internal specification, <c>Given_an_endpoint_navigating_a_typermedia_type_only_a_remembered_down_peer_serves</c>:<br/>
/// a remembered-but-down peer is not deterministically producible through the public API today.</summary>
public class Given_an_endpoint_navigating_a_typermedia_type_with_no_live_route : UniversalTestBase
{
   readonly FakeTimeProvider _clock = new();
   readonly TestingEndpointHost _host;
   readonly BestEffortEndpoint _navigatorEndpoint;
   IRemotableTypermediaNavigator _navigator = null!;

   public Given_an_endpoint_navigating_a_typermedia_type_with_no_live_route()
   {
      _host = CurrentTestsEndpointHost.Create();
      _navigatorEndpoint = _host.RegisterEndpoint(new NavigatorEndpointDeclaration(_clock));
   }

   class NavigatorEndpointDeclaration(TimeProvider clock) : BestEffortEndpointDeclaration<NavigatorEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Navigator";
      public static EndpointId Id => new(Guid.Parse("6F8D2C15-B7A9-4E30-95D6-1A4B8C7E2F90"));

      readonly TimeProvider _clock = clock;
      protected override void RegisterComponents(IComponentRegistrar registrar)
      {
         registrar.RequireTessagingSpecificationTypeMappings();
         registrar.Register(Singleton.For<TimeProvider>().Instance(_clock));
      }

      protected override TimeSpan? HandlerAvailabilityTimeout => TimeSpan.FromMinutes(1);
   }

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync().caf();
      _navigator = _navigatorEndpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync().caf();

   [PCT] public async Task the_callers_shorter_deadline_ends_the_wait_before_the_handler_patience_runs_out()
   {
      var call = _navigator.GetAsync(new TueryNothingServes(), deadline: RemoteCallDeadline.Seconds(10, _clock));
      _clock.Advance(TimeSpan.FromSeconds(10));
      var failure = (await InvokingAsync(() => call.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<TessageNotExecutedException>()).Which;
      (failure.InnerException is TimeoutException).Must().BeTrue();
   }

   [PCT] public async Task readiness_uses_the_same_clock_for_its_own_patience()
   {
      var waiting = _navigatorEndpoint.AwaitReadinessAsync(ReadinessTypes.These(typeof(TueryNothingServes)), timeout: TimeSpan.FromMinutes(2));
      _clock.Advance(TimeSpan.FromMinutes(1));
      waiting.IsCompleted.Must().BeFalse();
      _clock.Advance(TimeSpan.FromMinutes(1));
      await InvokingAsync(() => waiting.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<EndpointNotReadyException>();
   }

   [PCT] public async Task navigating_a_type_nothing_it_ever_met_serves_fails_after_patience_naming_the_probable_deployment_error()
   {
      var call = _navigator.GetAsync(new TueryNothingServes());
      _clock.Advance(TimeSpan.FromSeconds(59));
      call.IsCompleted.Must().BeFalse();
      _clock.Advance(TimeSpan.FromSeconds(1));
      (await InvokingAsync(() => call.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<NoHandlerForTypermediaTypeException>())
         .Which.Message.Must().Contain(typeof(TueryNothingServes).FullName!)
         .Contain("handler-availability timeout")
         .Contain("Nothing this endpoint has ever discovered serves the type");
   }
}
