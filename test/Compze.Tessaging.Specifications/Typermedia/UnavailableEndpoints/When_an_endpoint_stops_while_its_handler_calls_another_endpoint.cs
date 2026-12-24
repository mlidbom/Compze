using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Specifications.BestEffort;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The Caller's handler, which serves a call from outside, calls another endpoint, and the Caller's stop waits for the handler.</summary>
public abstract class When_an_endpoint_stops_while_its_handler_calls_another_endpoint : CallerSpecification
{
   async Task<string> GetFailureOfCallThatWaitedSinceBeforeTheStopAsync<TException>()
   {
      var callToHandler = await StartCallToCallersHandlerAsync();
      AllowCallersHandlerToCallTheServer();
      await AwaitCallersHandlerCallingTheServerAsync();
      AssertStillWaiting(callToHandler);

      await Caller.StopAsync().WaitAsync(WaitTimeout);
      return await GetHandlersFailureAsync<TException>(callToHandler);
   }

   async Task<string> GetFailureOfCallMadeDuringTheStopAsync<TException>()
   {
      var callToHandler = await StartCallToCallersHandlerAsync();
      var stopping = Caller.StopAsync();
      AllowCallersHandlerToCallTheServer();

      await stopping.WaitAsync(WaitTimeout);
      return await GetHandlersFailureAsync<TException>(callToHandler);
   }

   static async Task<string> GetHandlersFailureAsync<TException>(Task callToHandler)
   {
      var message = (await GetFailureAsync<TessageHandlerFailedException>(callToHandler)).Message;
      message.Must().Contain(typeof(TException).FullName!);
      return message;
   }

   public class that_the_endpoint_has_not_discovered : When_an_endpoint_stops_while_its_handler_calls_another_endpoint
   {
      [PCT] public async Task a_call_that_already_waited_fails_at_once_saying_that_the_endpoint_was_stopping() =>
         (await GetFailureOfCallThatWaitedSinceBeforeTheStopAsync<NoHandlerForTypermediaTypeException>()).Must().Contain("the endpoint was stopping");

      [PCT] public async Task a_call_made_during_the_stop_fails_at_once_saying_that_the_endpoint_was_stopping() =>
         (await GetFailureOfCallMadeDuringTheStopAsync<NoHandlerForTypermediaTypeException>()).Must().Contain("the endpoint was stopping");
   }

   public class and_two_that_handle_the_calls_type_are_connected : When_an_endpoint_stops_while_its_handler_calls_another_endpoint
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var server = await StartServerInstanceAsync();
         var otherServer = new OtherServerDeclaration().Build(TestEnv.DIContainer.CreateTestingContainerBuilder(), new DiscoveryEnvironment());
         Disposables.Add(otherServer);
         await otherServer.StartAsync();
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(server.Endpoint, typeof(RecordNumberTommand)),
                             new ControlledEndpointDiscovery.Peer(otherServer, typeof(SecondEndpointOnlyTuery)));
      }

      [PCT] public async Task a_call_that_already_waited_fails_at_once_saying_that_the_endpoint_was_stopping() =>
         (await GetFailureOfCallThatWaitedSinceBeforeTheStopAsync<MultipleHandlersForTypermediaTypeException>()).Must().Contain("the endpoint was stopping");
   }

   public class that_is_connected : When_an_endpoint_stops_while_its_handler_calls_another_endpoint
   {
      ServerInstance _server = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _server = await StartServerInstanceAsync();
         await DiscoverAsync(new ControlledEndpointDiscovery.Peer(_server.Endpoint, typeof(NumberTuery)));
      }

      [PCT] public async Task a_call_made_during_the_stop_goes_through()
      {
         var callToHandler = await StartCallToCallersHandlerAsync();
         var stopping = Caller.StopAsync();
         AllowCallersHandlerToCallTheServer();

         await callToHandler.WaitAsync(WaitTimeout);
         await stopping.WaitAsync(WaitTimeout);
         _server.Executed.Must().SequenceEqual([nameof(NumberTuery)]);
      }
   }
}
