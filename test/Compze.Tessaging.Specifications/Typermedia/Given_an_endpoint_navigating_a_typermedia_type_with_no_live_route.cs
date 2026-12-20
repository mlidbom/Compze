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

///<summary>Navigation waits for the handler availability timeout before reporting a missing route. The error<br/>
/// identifies a probable deployment or configuration problem if no discovered endpoint serves the type.<br/>
/// For a known but disconnected peer, see<br/>
/// <c>InternalSpecifications.Given_an_endpoint_navigating_a_typermedia_type_only_a_known_down_peer_serves</c>.</summary>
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

   [PCT] public async Task the_callers_shorter_deadline_ends_the_wait_before_the_handler_availability_timeout_expires()
   {
      var call = _navigator.GetAsync(new UnhandledTuery(), deadline: RemoteCallDeadline.Seconds(10, _clock));
      _clock.Advance(TimeSpan.FromSeconds(10));
      var failure = (await InvokingAsync(() => call.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<TessageNotExecutedException>()).Which;
      (failure.InnerException is TimeoutException).Must().BeTrue();
   }

   [PCT] public async Task readiness_uses_the_same_clock_for_its_own_timeout()
   {
      var waiting = _navigatorEndpoint.AwaitReadinessAsync(ReadinessTypes.From(typeof(UnhandledTuery)), timeout: TimeSpan.FromMinutes(2));
      _clock.Advance(TimeSpan.FromMinutes(1));
      waiting.IsCompleted.Must().BeFalse();
      _clock.Advance(TimeSpan.FromMinutes(1));
      await InvokingAsync(() => waiting.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<EndpointNotReadyException>();
   }

   [PCT] public async Task navigating_a_type_no_discovered_endpoint_serves_fails_after_the_timeout_naming_the_probable_deployment_error()
   {
      var call = _navigator.GetAsync(new UnhandledTuery());
      _clock.Advance(TimeSpan.FromSeconds(59));
      call.IsCompleted.Must().BeFalse();
      _clock.Advance(TimeSpan.FromSeconds(1));
      (await InvokingAsync(() => call.WaitAsync(TimeSpan.FromSeconds(10))).Must().ThrowAsync<NoHandlerForTypermediaTypeException>())
         .Which.Message.Must().Contain(typeof(UnhandledTuery).FullName!)
         .Contain("handler-availability timeout")
         .Contain("Nothing this endpoint has ever discovered serves the type");
   }
}
