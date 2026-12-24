using System.Collections.Concurrent;
using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>Two endpoints stop at once while an observer of each runs, as when a host stops them. Once neither discovers other endpoints any<br/>
/// more, each observer sends a tuery that the other endpoint handles.</summary>
public class When_two_endpoints_whose_tevent_observers_call_each_other_stop : UniversalTestBase
{
   static readonly WaitTimeout TestTimeout = WaitTimeout.Seconds(30);

   readonly IThreadGate _callingGate = IThreadGate.NewClosed(TestTimeout, "calling the other endpoint");
   readonly ConcurrentQueue<Exception> _callFailures = new();
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly BestEffortEndpoint[] _endpoints;
   TimeSpan _stopDurationFromCalls;

   public When_two_endpoints_whose_tevent_observers_call_each_other_stop() =>
      _endpoints = [_host.RegisterEndpoint(new AdderDeclaration(this)), _host.RegisterEndpoint(new CounterDeclaration(this))];

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      foreach(var endpoint in _endpoints) await endpoint.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new CountedPublication());
      await _callingGate.AwaitQueueLengthEqualToAsync(2);
      var waitingCalls = _endpoints.Select(it => it.ServiceLocator.Resolve<IRemotableTypermediaNavigator>().GetAsync(new UnhandledTuery())).ToList();

      var stopping = Task.WhenAll(_endpoints.Select(it => it.StopAsync()));
      foreach(var waitingCall in waitingCalls) await StopEndedWait.GetFailureAsync(waitingCall);
      foreach(var endpoint in _endpoints) await StopEndedWait.AwaitDiscoveryEndedAsync(endpoint);
      var callsStartedAt = Stopwatch.GetTimestamp();
      _callingGate.Open();
      await stopping;
      _stopDurationFromCalls = Stopwatch.GetElapsedTime(callsStartedAt);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _callingGate.Open();
      //Each endpoint subscribes to the other's tevent too, and can stop before it has delivered its own: the tevent then stays in flight.
      await _host.DisposeWithoutAwaitingTessagesInFlightAsync();
   }

   [PCT] public void neither_stop_waits_for_the_other_endpoint() => _stopDurationFromCalls.Must().BeLessThan(TimeSpan.FromSeconds(10));

   ///<summary>Neither endpoint executes a call from another endpoint once its stop has begun. A caller can't tell that when the other endpoint<br/>
   /// closes the connection just as the call is sent.</summary>
   [PCT] public void both_tueries_fail_saying_that_they_were_not_executed_or_that_their_outcome_is_unknown()
   {
      _callFailures.Count.Must().Be(2);
      foreach(var failure in _callFailures) (failure is TessageNotExecutedException or TessageOutcomeUnknownException).Must().BeTrue();
   }

   async Task CallAsync(Func<Task> call)
   {
      await _callingGate.AwaitPassThroughAsync();
      _callFailures.Enqueue((await InvokingAsync(call).Must().ThrowAsync<Exception>()).Which);
   }

   abstract class CallingEndpointDeclaration<TIdentity>(When_two_endpoints_whose_tevent_observers_call_each_other_stop specification) : BestEffortEndpointDeclaration<TIdentity>
      where TIdentity : IEndpointIdentity
   {
      readonly When_two_endpoints_whose_tevent_observers_call_each_other_stop _specification = specification;
      bool _hasCalled;

      protected override TimeSpan? HandlerAvailabilityTimeout => TimeSpan.FromHours(1);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();

      ///<summary>Calls the other endpoint at the first tevent. The endpoint observes the other one's too.</summary>
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe.ForTevent(async (ICountTevent.Published _, IScopeResolver scope) =>
      {
         if(_hasCalled) return;
         _hasCalled = true; //An observer gets one tevent at a time.
         await _specification.CallAsync(() => CallOtherEndpointAsync(scope.Resolve<IRemotableTypermediaNavigator>()));
      });

      protected abstract Task CallOtherEndpointAsync(IRemotableTypermediaNavigator navigator);
   }

   sealed class AdderDeclaration(When_two_endpoints_whose_tevent_observers_call_each_other_stop specification) : CallingEndpointDeclaration<AdderDeclaration>(specification), IEndpointIdentity
   {
      public static string Name => "Adder";
      public static EndpointId Id { get; } = new(Guid.Parse("8C27F5D0-6E1B-4A93-B04C-D7E92A3F581D"));
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery tuery) => new NumberResource { Value = tuery.Left + tuery.Right });
      protected override async Task CallOtherEndpointAsync(IRemotableTypermediaNavigator navigator) => await navigator.GetAsync(new NumberTuery());
   }

   sealed class CounterDeclaration(When_two_endpoints_whose_tevent_observers_call_each_other_stop specification) : CallingEndpointDeclaration<CounterDeclaration>(specification), IEndpointIdentity
   {
      public static string Name => "Counter";
      public static EndpointId Id { get; } = new(Guid.Parse("E05D8A3B-94C7-4F12-8B6A-2F71C0D9465E"));
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((NumberTuery _) => new NumberResource { Value = 1 });
      protected override async Task CallOtherEndpointAsync(IRemotableTypermediaNavigator navigator) => await navigator.GetAsync(new AddTuery());
   }
}
