using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Hosting.Testing;
using Compze.Tessaging.Typermedia;
using Compze.Tessaging.Typermedia.Client;
using Compze.Tests.Infrastructure;
using Compze.Tests.Infrastructure.Clock;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using Microsoft.Extensions.Time.Testing;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls
{
   public class with_independent_clocks : UniversalTestBase
   {
      readonly TimerRacingFakeTimeProvider _caller = new(new DateTimeOffset(2031, 1, 1, 0, 0, 0, TimeSpan.Zero));
      readonly FakeTimeProvider _receiver = new(new DateTimeOffset(2040, 1, 1, 0, 0, 0, TimeSpan.Zero));
      readonly TestingEndpointHost _host = MatrixEndpointHost.Create();
      Server _server = null!;
      TypermediaClient _client = null!;

      protected override async Task InitializeAsyncInternal()
      {
         _server = new Server(clock: _receiver);
         var endpoint = _host.RegisterEndpoint(_server);
         await _host.StartAsync();
         _client = await MatrixTypermediaClient.ConnectToAsync(endpoint.Address!, registrar =>
         {
            registrar.RequireTessagingSpecificationTypeMappings();
            registrar.Register(Singleton.For<TimeProvider>().Instance(_caller));
         });
      }

      protected override async Task DisposeAsyncInternal()
      {
         _server.ReleaseAll();
         await _client.DisposeAsync();
         await _host.DisposeAsync();
      }

      [PCT] public async Task time_before_sending_counts_and_the_receiver_can_expire_the_remainder()
      {
         var deadline = RemoteCallDeadline.Seconds(30, _caller);
         _caller.Advance(TimeSpan.FromSeconds(10));
         var held = _server.Call("receiver");
         var result = _client.Navigator.GetAsync(new GreetingTuery { Name = "receiver" }, deadline: deadline);
         try
         {
            (await held.Entered.Task.WaitAsync(CallTimeout)).Instant.Must().Be(_receiver.GetUtcNow().AddSeconds(20));
            _receiver.Advance(TimeSpan.FromSeconds(19));
            held.CancellationObserved.Task.IsCompleted.Must().BeFalse();
            _receiver.Advance(TimeSpan.FromSeconds(1));
            await held.CancellationObserved.Task.WaitAsync(CallTimeout);
         }
         finally { held.Release.TrySetResult(); }
         var failure = (await InvokingAsync(() => result.WaitAsync(CallTimeout)).Must().ThrowAsync<TessageOutcomeUnknownException>()).Which;
         (failure.InnerException is TimeoutException).Must().BeTrue();
      }

      [PCT] public async Task the_callers_clock_ends_a_call_while_the_receiver_clock_is_still()
      {
         var held = _server.Call("caller");
         var result = _client.Navigator.GetAsync(new GreetingTuery { Name = "caller" });
         try
         {
            (await held.Entered.Task.WaitAsync(CallTimeout)).Instant.Must().Be(_receiver.GetUtcNow().AddMinutes(5));
            _caller.Advance(TimeSpan.FromMinutes(5));
            var failure = (await InvokingAsync(() => result.WaitAsync(CallTimeout)).Must().ThrowAsync<TessageOutcomeUnknownException>()).Which;
            (failure.InnerException is TimeoutException).Must().BeTrue();
            await held.CancellationObserved.Task.WaitAsync(CallTimeout);
         }
         finally { held.Release.TrySetResult(); }
      }

      [PCT] public async Task a_call_whose_deadline_the_callers_clock_comes_closer_to_as_the_calls_timer_is_set_ends_at_the_very_tick_of_its_deadline()
      {
         var remaining = TimeSpan.FromSeconds(40);
         var deadline = new RemoteCallDeadline(remaining, _caller);
         var advanced = _caller.AdvanceBeforeTimerCounts(remaining, TimeSpan.FromSeconds(15));
         var held = _server.Call("closer");
         var result = _client.Navigator.GetAsync(new GreetingTuery { Name = "closer" }, deadline: deadline);
         try
         {
            await advanced.WaitAsync(CallTimeout);
            await held.Entered.Task.WaitAsync(CallTimeout);
            _caller.SetUtcNow(deadline.Instant.AddTicks(-1));
            result.IsCompleted.Must().BeFalse();
            _caller.SetUtcNow(deadline.Instant);
            var failure = (await InvokingAsync(() => result.WaitAsync(CallTimeout)).Must().ThrowAsync<TessageOutcomeUnknownException>()).Which;
            (failure.InnerException is TimeoutException).Must().BeTrue();
         }
         finally { held.Release.TrySetResult(); }
      }

      [PCT] public async Task a_composed_navigation_does_not_restart_the_budget_between_steps()
      {
         var chain = NavigationSpecification.Get(new GreetingTuery { Name = "chain" })
                                            .Post(it => RegisterGreeterTommand.Create(it.Message));
         var result = _client.Navigator.NavigateAsync(chain, deadline: RemoteCallDeadline.Minutes(2, _caller));
         var held = _server.Call("chain");
         try
         {
            (await held.Entered.Task.WaitAsync(CallTimeout)).Instant.Must().Be(_receiver.GetUtcNow().AddMinutes(2));
            _caller.Advance(TimeSpan.FromSeconds(35));
         }
         finally { held.Release.TrySetResult(); }
         await result.WaitAsync(CallTimeout);
         (await _server.ResultPostDeadline.Task.WaitAsync(CallTimeout)).Instant.Must().Be(_receiver.GetUtcNow().AddSeconds(85));
         _server.CommittedPosts.Must().Be(1);
      }

      [PCT] public async Task an_expired_absolute_instant_rejects_a_call_before_sending()
      {
         var deadline = new RemoteCallDeadline(_caller.GetUtcNow());
         await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("expired"), deadline: deadline))
              .Must().ThrowAsync<TessageNotExecutedException>();
         _server.Posts.Must().Be(0);
      }
   }
}
