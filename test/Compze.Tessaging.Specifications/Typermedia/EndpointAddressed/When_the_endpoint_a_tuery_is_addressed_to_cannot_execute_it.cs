using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;

///<summary>Another endpoint that handles the tuery's type runs throughout, and never executes a tuery addressed to someone else.</summary>
public class When_the_endpoint_a_tuery_is_addressed_to_cannot_execute_it : UniversalTestBase
{
   static readonly TimeSpan OutcomeTimeout = TimeSpan.FromSeconds(10);

   readonly FakeTimeProvider _clock = new();
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly EditorEndpointDeclaration<FirstEditor> _firstEditor = new();
   readonly BestEffortEndpoint _navigatorEndpoint;
   IRemotableTypermediaNavigator _navigator = null!;

   public When_the_endpoint_a_tuery_is_addressed_to_cannot_execute_it()
   {
      _navigatorEndpoint = _host.RegisterEndpoint(new NavigatorEndpointDeclaration(_clock));
      _host.RegisterEndpoint(_firstEditor);
      _host.RegisterEndpoint(new EditorDirectoryEndpointDeclaration());
   }

   class NavigatorEndpointDeclaration(TimeProvider clock) : BestEffortEndpointDeclaration<NavigatorEndpointDeclaration>, IEndpointIdentity
   {
      public static string Name => "Navigator";
      public static EndpointId Id { get; } = new(Guid.Parse("19d86fa5-4c0b-4e72-9f37-b2a165e8d04c"));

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
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      _navigator = _navigatorEndpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
   }

   protected override async Task DisposeAsyncInternal() => await _host.DisposeAsync();

   async Task<string> GetFailureMessageAfterTimeoutAsync(EndpointId endpoint)
   {
      var call = _navigator.GetAsync(new DocumentTuery(endpoint, "a.md"));
      _clock.Advance(TimeSpan.FromSeconds(59));
      call.IsCompleted.Must().BeFalse();
      _clock.Advance(TimeSpan.FromSeconds(1));
      var failure = (await InvokingAsync(() => call.WaitAsync(OutcomeTimeout)).Must().ThrowAsync<NoHandlerForTypermediaTypeException>()).Which;
      _firstEditor.Handled.Must().BeEmpty();
      return failure.Message;
   }

   [PCT] public async Task because_it_is_not_running_the_call_fails_after_the_handler_availability_timeout_naming_it_as_not_connected() =>
      (await GetFailureMessageAfterTimeoutAsync(SecondEditor.Id)).Must().Contain(SecondEditor.Id.ToString())
                                                                 .Contain(typeof(DocumentTuery).FullName!)
                                                                 .Contain("not connected");

   [PCT] public async Task because_it_has_no_handler_for_the_type_the_call_fails_after_the_timeout_naming_it_as_connected_without_one() =>
      (await GetFailureMessageAfterTimeoutAsync(EditorDirectoryEndpointDeclaration.Id)).Must().Contain(EditorDirectoryEndpointDeclaration.Id.ToString())
                                                                                       .Contain("connected but advertises no handler");

   [PCT] public async Task because_the_sending_endpoint_itself_has_no_handler_for_the_type_the_call_fails_at_once() =>
      (await InvokingAsync(() => _navigator.GetAsync(new DocumentTuery(NavigatorEndpointDeclaration.Id, "a.md")).WaitAsync(OutcomeTimeout)).Must().ThrowAsync<NoHandlerForTypermediaTypeException>())
     .Which.Message.Must().Contain("the endpoint that sent it");

   [PCT] public void because_the_sending_endpoint_itself_has_no_handler_for_the_type_the_synchronous_call_fails_at_once_too() =>
      Invoking(() => _navigator.Get(new DocumentTuery(NavigatorEndpointDeclaration.Id, "a.md"))).Must().Throw<NoHandlerForTypermediaTypeException>();

   [PCT] public async Task because_it_has_not_started_yet_the_call_waits_and_succeeds_once_it_has()
   {
      var call = _navigator.GetAsync(new DocumentTuery(SecondEditor.Id, "a.md"));
      call.IsCompleted.Must().BeFalse();

      await _host.RegisterEndpoint(new EditorEndpointDeclaration<SecondEditor>()).StartAsync();

      (await call.WaitAsync(OutcomeTimeout)).Editor.Must().Be(SecondEditor.Name);
      _firstEditor.Handled.Must().BeEmpty();
   }

   [PCT] public async Task because_the_tuery_names_no_endpoint_the_call_fails_at_once() =>
      (await InvokingAsync(() => _navigator.GetAsync(new UnaddressedTuery()).WaitAsync(OutcomeTimeout)).Must().ThrowAsync<Exception>())
     .Which.Message.Must().Contain(typeof(UnaddressedTuery).FullName!);
}
