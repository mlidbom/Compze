using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>The handler that executes the tuery runs on when the endpoint is forced to stop. The stop closes the connection at once and then waits<br/>
/// for the handler, so the stopping process goes on listening while the tuery is asked again. It must not use up the one time that a tuery is<br/>
/// asked again.</summary>
public class When_an_endpoint_is_forced_to_stop_while_it_executes_a_tuery : ReplacedServerSpecification
{
   protected override TimeProvider ServerClock { get; } = new FakeTimeProvider(); //The Server's stop never gives up waiting for the handler.

   async Task AssertAnsweredByTheNextProcessAsync(Func<IRemotableTypermediaNavigator, Task<Greeting>> call)
   {
      var outcome = call(Navigator);
      await Server.GreetingBegun;
      var stopping = Server.Endpoint.StopAsync(new CancellationToken(canceled: true));
      await AwaitRouteClosedAsync(outcome);
      AssertStillWaiting(outcome);
      stopping.IsCompleted.Must().BeFalse();

      var next = await StartServerInstanceAsync();
      next.ReleaseGreeting();
      await DiscoverNextProcessAsync(next);

      (await outcome.WaitAsync(WaitTimeout)).Message.Must().Be("asked again");
      next.GreetingExecutions.Must().Be(1);
      Server.GreetingExecutions.Must().Be(1);

      Server.ReleaseGreeting();
      await stopping.WaitAsync(WaitTimeout);
   }

   [PCT] public Task an_asynchronous_tuery_waits_for_the_endpoints_next_process_which_answers_it() =>
      AssertAnsweredByTheNextProcessAsync(navigator => navigator.GetAsync(new GreetingTuery { Name = "asked again" }));

   [PCT] public Task a_synchronous_tuery_waits_for_the_endpoints_next_process_which_answers_it() =>
      AssertAnsweredByTheNextProcessAsync(navigator => CallSynchronously(() => navigator.Get(new GreetingTuery { Name = "asked again" })));
}
