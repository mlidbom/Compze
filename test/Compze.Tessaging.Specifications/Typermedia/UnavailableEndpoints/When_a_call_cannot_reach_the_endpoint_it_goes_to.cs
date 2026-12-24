using Compze.Must;
using Compze.Tessaging.Endpoints.BestEffort;
using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Specifications.FramedConnections;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Server's process can't be reached at the address at which the Caller has discovered it, and the Caller hasn't learned that from its<br/>
/// registry: as in the first second after the process was killed.</summary>
public abstract class When_a_call_cannot_reach_the_endpoint_it_goes_to : ReplacedServerSpecification
{
   ///<summary>Starts <paramref name="call"/> as the base does, and again as long as its outcome is unknown: the Caller sends a call in vain over the<br/>
   /// connection it had until it has noticed that the connection has ended.</summary>
   ///<remarks>Only a tommand's outcome is unknown then. A tuery is asked again, and if that fails too, its failure says that its connection was lost.<br/>
   /// So where the failure matters, the call is a tommand.</remarks>
   private protected override async Task<Task<TResult>> StartWaitingCallAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call)
   {
      var outcome = await StartUntilConnectionIsKnownToHaveEndedAsync(call, AwaitRouteClosedAsync);
      AssertStillWaiting(outcome);
      return outcome;
   }

   ///<summary>Starts <paramref name="call"/>, and awaits <paramref name="progress"/> of it, again as long as the call's outcome is unknown.</summary>
   async Task<Task<TResult>> StartUntilConnectionIsKnownToHaveEndedAsync<TResult>(Func<IRemotableTypermediaNavigator, Task<TResult>> call, Func<Task, Task> progress)
   {
      while(true)
      {
         var outcome = call(Navigator);
         await progress(outcome);
         if(outcome.Exception?.InnerException is not TessageOutcomeUnknownException) return outcome;
      }
   }

   static async Task AwaitEndAsync(Task call) => await call.WaitAsync(WaitTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);

   async Task AssertExecutedOnceByTheNextProcessAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
   {
      var outcome = await StartWaitingCallAsync(call);
      var next = await StartServerInstanceAsync();
      await DiscoverNextProcessAsync(next);

      await outcome.WaitAsync(WaitTimeout);
      next.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      Server.Executed.Must().BeEmpty();
   }

   public class because_the_endpoint_has_stopped : When_a_call_cannot_reach_the_endpoint_it_goes_to
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await Server.Endpoint.StopAsync();
      }

      [PCT] public Task the_endpoints_next_process_executes_an_asynchronous_call_once() => AssertExecutedOnceByTheNextProcessAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task the_endpoints_next_process_executes_a_synchronous_call_once() => AssertExecutedOnceByTheNextProcessAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      async Task AssertFailsWhenTheTimeoutEndsAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         var outcome = await StartWaitingCallAsync(call);
         Clock.Advance(HandlerTimeout - TimeSpan.FromSeconds(1));
         AssertStillWaiting(outcome);
         Clock.Advance(TimeSpan.FromSeconds(1));
         (await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome)).Message.Must().Contain(ServerDeclaration.Id.ToString())
                                                                              .Contain("known and currently down");
      }

      [PCT] public Task and_no_next_process_starts_an_asynchronous_call_fails_when_the_timeout_ends_saying_that_the_endpoint_is_down() =>
         AssertFailsWhenTheTimeoutEndsAsync(navigator => navigator.PostAsync(RecordNumberTommand.Create(1)));

      [PCT] public Task and_no_next_process_starts_a_synchronous_call_fails_when_the_timeout_ends_saying_that_the_endpoint_is_down() =>
         AssertFailsWhenTheTimeoutEndsAsync(navigator => CallSynchronously(() => navigator.Post(RecordNumberTommand.Create(1))));

      [PCT] public async Task stopping_the_calling_endpoint_ends_the_calls_wait_saying_that_the_call_was_not_executed()
      {
         var outcome = await StartWaitingCallAsync(navigator => navigator.PostAsync(RecordNumberTommand.Create(1)));
         var stopping = Caller.StopAsync();
         (await GetFailureAsync<TessageNotExecutedException>(outcome)).Message.Must().Contain("Could not send to");
         await stopping.WaitAsync(WaitTimeout);
      }
   }

   ///<summary>The Caller discovers the Server through a relay, whose address stays the same whatever process it leads to, if any.</summary>
   public class at_an_address_that_leads_to_a_process_again_later : When_a_call_cannot_reach_the_endpoint_it_goes_to
   {
      private protected DeliveryRelay Relay { get; private set; } = null!;

      protected override async Task<EndpointAddress> GetDiscoveredAddressAsync(BestEffortEndpoint server)
      {
         Relay = await DeliveryRelay.StartAsync(server.Address!);
         return Relay.Address;
      }

      protected override async Task DisposeAsyncInternal()
      {
         await base.DisposeAsyncInternal();
         await Relay.DisposeAsync();
      }

      async Task AssertExecutedOnceByTheSameProcessAsync(Func<IRemotableTypermediaNavigator, Task<NumberResource>> call)
      {
         Relay.Block().EndConnections();
         var outcome = await StartWaitingCallAsync(call);
         Relay.Unblock();

         await ReconcileUntilCompletedAsync(outcome);
         Server.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      }

      [PCT] public Task the_same_process_executes_an_asynchronous_call_once_it_can_be_reached_again() =>
         AssertExecutedOnceByTheSameProcessAsync(navigator => navigator.GetAsync(new NumberTuery()));

      [PCT] public Task the_same_process_executes_a_synchronous_call_once_it_can_be_reached_again() =>
         AssertExecutedOnceByTheSameProcessAsync(navigator => CallSynchronously(() => navigator.Get(new NumberTuery())));

      [PCT] public async Task the_endpoints_next_process_executes_the_call_once()
      {
         Relay.Block().EndConnections();
         var outcome = await StartWaitingCallAsync(navigator => navigator.GetAsync(new NumberTuery()));
         var next = await StartServerInstanceAsync();
         Relay.Destination = next.Endpoint.Address!;
         Relay.Unblock();

         await ReconcileUntilCompletedAsync(outcome);
         next.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
         Server.Executed.Must().BeEmpty();
      }

      [PCT] public async Task the_time_the_call_spends_failing_to_connect_counts_against_the_timeout()
      {
         var blockade = Relay.Block();
         var outcome = await StartUntilConnectionIsKnownToHaveEndedAsync(navigator => navigator.PostAsync(RecordNumberTommand.Create(1)), it => Task.WhenAny(it, blockade.ConnectionHeld));
         Clock.Advance(TimeSpan.FromSeconds(40));
         blockade.EndConnections();
         await AwaitRouteClosedAsync(outcome);

         Clock.Advance(TimeSpan.FromSeconds(19));
         AssertStillWaiting(outcome);
         Clock.Advance(TimeSpan.FromSeconds(1));
         await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome);
      }
   }

   ///<summary>The Server's next process speaks a version of the transport protocol that no Compze speaks yet, so it is simulated.</summary>
   public class and_the_endpoints_next_process_at_the_same_address_speaks_another_version_of_the_transport_protocol : at_an_address_that_leads_to_a_process_again_later
   {
      readonly SimulatedNextVersionEndpoint _next = SimulatedNextVersionEndpoint.CreateForMatrixTransport();

      public and_the_endpoints_next_process_at_the_same_address_speaks_another_version_of_the_transport_protocol() => Disposables.Add(_next);

      static void SkipOverNamedPipes() =>
         Xunit.Assert.SkipWhen(FramedConnectionWire.UsesNamedPipes, "The name of a pipe says which version its server speaks, so a process that speaks another version never listens at the same address.");

      [PCT] public async Task a_call_that_reaches_it_fails_at_once_saying_which_version_it_speaks()
      {
         SkipOverNamedPipes();
         Relay.Block().EndConnections();
         Relay.Destination = _next.Address;
         Relay.Unblock();

         var outcome = await StartUntilConnectionIsKnownToHaveEndedAsync(navigator => navigator.PostAsync(RecordNumberTommand.Create(1)),
                                                                         AwaitEndAsync);
         var mismatch = (await GetFailureAsync<TessageNotExecutedException>(outcome)).InnerException.Must().BeAssignableTo<ProtocolVersionMismatchException>().Actual;
         mismatch.EndpointProtocolVersion.Must().Be((int)SimulatedNextVersionEndpoint.ProtocolVersion);
      }

      [PCT] public async Task a_call_that_waits_for_the_next_process_fails_when_the_timeout_ends_naming_its_address_and_the_version_it_speaks()
      {
         SkipOverNamedPipes();
         Relay.Block().EndConnections();
         var outcome = await StartWaitingCallAsync(navigator => navigator.PostAsync(RecordNumberTommand.Create(1)));
         Relay.Destination = _next.Address;
         Relay.Unblock();
         //By the second time the Caller has asked who listens there, it has recorded the first response.
         await ReconcileUntilAsync(() => _next.ConnectionCount >= 2);

         AssertStillWaiting(outcome);
         Clock.Advance(HandlerTimeout);
         (await GetFailureAsync<NoHandlerForTypermediaTypeException>(outcome)).Message.Must().Contain($"The endpoint at {Relay.Address.Uri} speaks version {SimulatedNextVersionEndpoint.ProtocolVersion} of Compze's transport protocol");
      }
   }
}
