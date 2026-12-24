using System.Diagnostics;
using Compze.DependencyInjection;
using Compze.DependencyInjection.Abstractions;
using Compze.Must;
using Compze.Tessaging.Endpoints;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.Typermedia.EndpointAddressed;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia;

///<summary>The Caller observes a tevent that it publishes itself, and stops while its observer runs. The observer then calls other endpoints:<br/>
/// only once the stop has ended the Caller's discovery of other endpoints, and two calls of an <see cref="UnhandledTuery"/>, which<br/>
/// would otherwise wait for a handler for an hour. The stop waits for the observer.</summary>
public abstract class When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops : UniversalTestBase
{
   static readonly WaitTimeout TestTimeout = WaitTimeout.Seconds(30);

   readonly IThreadGate _callingGate = IThreadGate.NewClosed(TestTimeout, "calling other endpoints");
   readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
   readonly BestEffortEndpoint _caller;

   protected When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops() => _caller = _host.RegisterEndpoint(new CallerDeclaration(this));

   protected TestingEndpointHost Host => _host;
   protected BestEffortEndpoint Caller => _caller;
   protected IRemotableTypermediaNavigator CallersNavigator { get; private set; } = null!;

   ///<summary>What the two calls that waited for a handler since before the stop failed with: the asynchronous one, then the synchronous one.</summary>
   IReadOnlyList<Exception> WaitingCallFailures { get; set; } = [];

   ///<summary>How long the stop took, from the observer's calls on.</summary>
   TimeSpan StopDurationFromCalls { get; set; }

   ///<summary>The calls the observer makes.</summary>
   protected abstract Task CallAsync(IRemotableTypermediaNavigator navigator);

   ///<summary>Runs once the Caller no longer discovers other endpoints, before its observer calls them.</summary>
   protected virtual Task OnCallersDiscoveryEndedAsync() => Task.CompletedTask;

   protected override async Task InitializeAsyncInternal()
   {
      await _host.StartAsync();
      await _host.AwaitEndpointsHaveDiscoveredEachOtherAsync();
      CallersNavigator = _caller.ServiceLocator.Resolve<IRemotableTypermediaNavigator>();
      await _caller.ServiceLocator.Resolve<IIndependentTeventPublisher>().PublishAsync(new CountedPublication { Number = 1 });
      await _callingGate.AwaitQueueLengthEqualToAsync(1);
      Task[] waitingCalls = [CallersNavigator.GetAsync(new UnhandledTuery()), Task.Run(() => CallersNavigator.Get(new UnhandledTuery()))];

      var stopping = _caller.StopAsync();
      WaitingCallFailures = [await StopEndedWait.GetFailureAsync(waitingCalls[0]), await StopEndedWait.GetFailureAsync(waitingCalls[1])];
      await StopEndedWait.AwaitDiscoveryEndedAsync(_caller);
      await OnCallersDiscoveryEndedAsync();
      var callsStartedAt = Stopwatch.GetTimestamp();
      _callingGate.Open();
      await stopping;
      StopDurationFromCalls = Stopwatch.GetElapsedTime(callsStartedAt);
   }

   protected override async Task DisposeAsyncInternal()
   {
      _callingGate.Open();
      await _host.DisposeAsync();
   }

   async Task ObserveAsync(IScopeResolver scope)
   {
      await _callingGate.AwaitPassThroughAsync();
      await CallAsync(scope.Resolve<IRemotableTypermediaNavigator>());
   }

   static async Task<Exception> GetCallFailureAsync(Func<Task> call) => (await InvokingAsync(call).Must().ThrowAsync<Exception>()).Which;

   static void AssertSaysThatTheEndpointWasStopping<TException>(IReadOnlyList<Exception> failures, Type tessageType) where TException : Exception
   {
      failures.Must().NotBeEmpty();
      foreach(var failure in failures)
      {
         failure.Must().BeAssignableTo<TException>();
         failure.Message.Must().Contain(tessageType.Name).Contain("the endpoint was stopping");
      }
   }

   public class that_is_connected : When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops
   {
      readonly SecondEditor _secondEditor = new();
      readonly List<int> _sums = [];
      readonly List<string> _editors = [];

      public that_is_connected()
      {
         Host.RegisterEndpoint(new AdderDeclaration());
         Host.RegisterEndpoint(new FirstEditor());
         Host.RegisterEndpoint(_secondEditor);
      }

      protected override async Task CallAsync(IRemotableTypermediaNavigator navigator)
      {
         _sums.Add((await navigator.GetAsync(new AddTuery { Left = 1, Right = 2 })).Value);
         _sums.Add((await Task.Run(() => navigator.Get(new AddTuery { Left = 3, Right = 4 }))).Value);
         _editors.Add((await navigator.GetAsync(new GetDocumentTuery(SecondEditor.Id, "a.md"))).Editor);
         _editors.Add((await Task.Run(() => navigator.Get(new GetDocumentTuery(FirstEditor.Id, "b.md")))).Editor);
         await navigator.PostAsync(new CloseDocumentTommand(SecondEditor.Id, "a.md"));
      }

      [PCT] public void an_asynchronous_and_a_synchronous_tuery_get_their_results() => _sums.Must().SequenceEqual([3, 7]);

      [PCT] public void an_endpoint_addressed_tuery_gets_its_result_from_the_endpoint_it_names() => _editors.Must().SequenceEqual([SecondEditor.Name, FirstEditor.Name]);

      [PCT] public void a_typermedia_tommand_is_handled() => _secondEditor.Handled.Must().SequenceEqual(["get a.md", "close a.md"]);

      [PCT] public async Task a_call_after_the_stop_has_ended_fails_saying_that_the_endpoint_has_stopped() =>
         (await GetCallFailureAsync(() => CallersNavigator.GetAsync(new AddTuery()))).Message.Must().Contain("The endpoint has stopped");

      [PCT] public async Task a_call_after_the_endpoint_is_disposed_fails_the_same_way()
      {
         await Caller.DisposeAsync();
         (await GetCallFailureAsync(() => CallersNavigator.GetAsync(new AddTuery()))).Message.Must().Contain("The endpoint has stopped");
      }
   }

   public class and_none_is_connected : When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops
   {
      readonly List<Exception> _failures = [];
      readonly List<Exception> _addressedFailures = [];

      protected override async Task CallAsync(IRemotableTypermediaNavigator navigator)
      {
         _failures.Add(await GetCallFailureAsync(() => navigator.GetAsync(new AddTuery())));
         _failures.Add(await GetCallFailureAsync(() => Task.Run(() => navigator.Get(new AddTuery()))));
         _addressedFailures.Add(await GetCallFailureAsync(() => navigator.GetAsync(new GetDocumentTuery(FirstEditor.Id, "a.md"))));
         _addressedFailures.Add(await GetCallFailureAsync(() => Task.Run(() => navigator.Get(new GetDocumentTuery(FirstEditor.Id, "a.md")))));
      }

      [PCT] public void an_asynchronous_and_a_synchronous_tuery_fail_saying_that_the_endpoint_was_stopping() =>
         AssertSaysThatTheEndpointWasStopping<NoHandlerForTypermediaTypeException>(_failures, typeof(AddTuery));

      [PCT] public void an_endpoint_addressed_tuery_fails_the_same_way() =>
         AssertSaysThatTheEndpointWasStopping<NoHandlerForTypermediaTypeException>(_addressedFailures, typeof(GetDocumentTuery));

      [PCT] public void an_asynchronous_and_a_synchronous_tuery_that_already_waited_for_a_handler_fail_the_same_way_without_waiting_any_longer() =>
         AssertSaysThatTheEndpointWasStopping<NoHandlerForTypermediaTypeException>(WaitingCallFailures, typeof(UnhandledTuery));
   }

   public class and_two_that_handle_the_tueries_type_are_connected : When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops
   {
      readonly List<Exception> _failures = [];

      public and_two_that_handle_the_tueries_type_are_connected()
      {
         Host.RegisterEndpoint(new AdderDeclaration());
         Host.RegisterEndpoint(new OtherAdderDeclaration());
      }

      protected override async Task CallAsync(IRemotableTypermediaNavigator navigator) => _failures.Add(await GetCallFailureAsync(() => navigator.GetAsync(new AddTuery())));

      [PCT] public void the_tuery_fails_saying_that_the_endpoint_was_stopping() =>
         AssertSaysThatTheEndpointWasStopping<MultipleHandlersForTypermediaTypeException>(_failures, typeof(AddTuery));
   }

   ///<summary>As when a host stops all its endpoints: the called endpoint was connected as the Caller's discovery ended, and has stopped since.</summary>
   public class that_has_stopped_in_the_meantime : When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops
   {
      readonly AdderDeclaration _adderDeclaration = new();
      readonly BestEffortEndpoint _adder;
      readonly List<Exception> _failures = [];

      public that_has_stopped_in_the_meantime() => _adder = Host.RegisterEndpoint(_adderDeclaration);

      protected override async Task OnCallersDiscoveryEndedAsync() => await _adder.StopAsync();

      protected override async Task CallAsync(IRemotableTypermediaNavigator navigator)
      {
         _failures.Add(await GetCallFailureAsync(() => navigator.GetAsync(new AddTuery())));
         _failures.Add(await GetCallFailureAsync(() => Task.Run(() => navigator.Get(new AddTuery()))));
      }

      ///<summary>The Caller can't tell that the stopped endpoint executed neither when it sends a call before it has noticed that the<br/>
      /// endpoint closed the connection.</summary>
      [PCT] public void an_asynchronous_and_a_synchronous_tuery_fail_saying_that_they_were_not_executed_or_that_their_outcome_is_unknown()
      {
         _failures.Count.Must().Be(2);
         foreach(var failure in _failures) (failure is TessageNotExecutedException or TessageOutcomeUnknownException).Must().BeTrue();
      }

      [PCT] public void the_stopped_endpoint_executes_neither_tuery() => _adderDeclaration.HandledTueries.Must().Be(0);

      [PCT] public void the_stop_does_not_wait_for_the_stopped_endpoint() => StopDurationFromCalls.Must().BeLessThan(TimeSpan.FromSeconds(10));
   }

   sealed class CallerDeclaration(When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops specification) : BestEffortEndpointDeclaration<CallerDeclaration>, IEndpointIdentity
   {
      readonly When_a_tevent_observer_calls_another_endpoint_while_its_endpoint_stops _specification = specification;

      public static string Name => "Caller";
      public static EndpointId Id { get; } = new(Guid.Parse("72E5B8C1-0F4D-4B96-A3D7-1C9E60F8425B"));
      protected override TimeSpan? HandlerAvailabilityTimeout => TimeSpan.FromHours(1);
      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void ObserveTevents(ITeventObservationRegistrar observe) => observe.ForTevent((ICountTevent.Published _, IScopeResolver scope) => _specification.ObserveAsync(scope));
   }

   abstract class AddingEndpointDeclaration<TIdentity> : BestEffortEndpointDeclaration<TIdentity> where TIdentity : IEndpointIdentity
   {
      int _handledTueries;

      protected override void RegisterComponents(IComponentRegistrar registrar) => registrar.RequireTessagingSpecificationTypeMappings();
      protected override void RegisterTueryHandlers(ITueryHandlerRegistrar handle) => handle.ForTuery((AddTuery tuery) =>
      {
         Interlocked.Increment(ref _handledTueries);
         return new NumberResource { Value = tuery.Left + tuery.Right };
      });

      ///<summary>How many tueries the endpoint's handler has run for.</summary>
      internal int HandledTueries => Volatile.Read(ref _handledTueries);
   }

   sealed class AdderDeclaration : AddingEndpointDeclaration<AdderDeclaration>, IEndpointIdentity
   {
      public static string Name => "Adder";
      public static EndpointId Id { get; } = new(Guid.Parse("D93A7F06-58B2-4E1C-9A60-4F7C2B15E8D4"));
   }

   sealed class OtherAdderDeclaration : AddingEndpointDeclaration<OtherAdderDeclaration>, IEndpointIdentity
   {
      public static string Name => "OtherAdder";
      public static EndpointId Id { get; } = new(Guid.Parse("1B6C4E92-A7D0-4358-8E2F-90D5F3A17C6E"));
   }
}
