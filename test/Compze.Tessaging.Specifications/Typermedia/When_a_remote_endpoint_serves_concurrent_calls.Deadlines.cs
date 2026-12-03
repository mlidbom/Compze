using Compze.DependencyInjection;
using Compze.Internals.Testing;
using Compze.Must;
using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.Matrix;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications.Typermedia;

public partial class When_a_remote_endpoint_serves_concurrent_calls
{
   [PCT] public async Task caller_cancellation_after_entry_reports_possible_execution_and_only_signals_that_handlers_token()
   {
      await CheckAsync(_client.Navigator, "wire");
      await CheckAsync(_endpoint.ServiceLocator.Resolve<IRemotableTypermediaNavigator>(), "loopback");

      async Task CheckAsync(IRemotableTypermediaNavigator navigator, string path)
      {
         var cancelled = _server.Call(path);
         var other = _server.Call(path + "-other");
         using var caller = new CancellationTokenSource();
         var first = navigator.GetAsync(new GreetingTuery { Name = path }, caller.Token);
         var second = navigator.GetAsync(new GreetingTuery { Name = path + "-other" });
         try
         {
            await Task.WhenAll(cancelled.Entered.Task, other.Entered.Task).WaitAsync(Patience);
            await caller.CancelAsync();
            var cancellation = (await InvokingAsync(() => first.WaitAsync(Patience)).Must().ThrowAsync<RemoteCallCanceledException>()).Which;
            cancellation.CancellationToken.Must().Be(caller.Token);
            cancellation.MayHaveExecuted.Must().BeTrue();
            first.IsCanceled.Must().BeTrue();
            await cancelled.CancellationObserved.Task.WaitAsync(Patience);
            other.CancellationObserved.Task.IsCompleted.Must().BeFalse();
            other.Release.TrySetResult();
            (await second.WaitAsync(Patience)).Message.Must().Be(path + "-other");
         }
         finally { _server.ReleaseAll(); }
      }
   }

   [PCT] public async Task cancellation_before_sending_preserves_the_original_token_and_proves_nonexecution()
   {
      using var caller = new CancellationTokenSource();
      await caller.CancelAsync();
      var attempt = _client.Navigator.PostAsync(RegisterGreeterTommand.Create("never sent"), caller.Token);
      var cancellation = (await InvokingAsync(() => attempt).Must().ThrowAsync<RemoteCallCanceledException>()).Which;
      cancellation.MayHaveExecuted.Must().BeFalse();
      cancellation.CancellationToken.Must().Be(caller.Token);
      attempt.IsCanceled.Must().BeTrue();
      _server.Posts.Must().Be(0);
   }

   [PCT] public async Task an_expired_deadline_refuses_the_post_without_entering_the_handler()
   {
      var deadline = new RemoteCallDeadline(DateTimeOffset.UtcNow.AddSeconds(-1));
      var failure = (await InvokingAsync(() => _client.Navigator.PostAsync(RegisterGreeterTommand.Create("expired"), deadline: deadline))
                          .Must().ThrowAsync<TessageNotExecutedException>()).Which;
      (failure.InnerException is TimeoutException).Must().BeTrue();
      _server.Posts.Must().Be(0);
   }

   [PCT] public async Task expiration_during_execution_signals_the_handler_and_reports_an_unknown_outcome_with_a_timeout_cause()
   {
      var held = _server.Call("expires");
      var attempt = _client.Navigator.GetAsync(new GreetingTuery { Name = "expires" }, deadline: RemoteCallDeadline.Seconds(2));
      try
      {
         await held.Entered.Task.WaitAsync(Patience);
         var failure = (await InvokingAsync(() => attempt.WaitAsync(Patience)).Must().ThrowAsync<TessageOutcomeUnknownException>()).Which;
         (failure.InnerException is TimeoutException).Must().BeTrue();
         await held.CancellationObserved.Task.WaitAsync(Patience);
      }
      finally { held.Release.TrySetResult(); }
   }

   [PCT] public async Task every_step_of_a_composed_navigation_receives_what_remains_of_the_one_budget_in_its_own_scope()
   {
      var deadline = new RemoteCallDeadline(TimeSpan.FromSeconds(30));
      var navigation = NavigationSpecification.Get(new GreetingTuery { Name = "chain" })
                                              .Post(answer => RegisterGreeterTommand.Create(answer.Message))
                                              .Post(_ => new RecordCallDeadlineTommand());
      var result = _client.Navigator.NavigateAsync(navigation, deadline: deadline);
      var first = _server.Call("chain");
      try
      {
         HowMuchLaterThanTheCallersDeadline(await first.Entered.Task.WaitAsync(Patience)).Must().Satisfy(IsOnlyTheTimeTheStepWasOnItsWay);
         //A budget that began again at each step would give the steps after this one deadlines three seconds later.
         await Task.Delay(TimeSpan.FromSeconds(3));
      }
      finally { first.Release.TrySetResult(); }
      await result.WaitAsync(Patience);
      HowMuchLaterThanTheCallersDeadline(await _server.ResultPostDeadline.Task.WaitAsync(Patience)).Must().Satisfy(IsOnlyTheTimeTheStepWasOnItsWay);
      HowMuchLaterThanTheCallersDeadline(await _server.VoidPostDeadline.Task.WaitAsync(Patience)).Must().Satisfy(IsOnlyTheTimeTheStepWasOnItsWay);

      TimeSpan HowMuchLaterThanTheCallersDeadline(RemoteCallDeadline theDeadlineAStepsHandlerSaw) => theDeadlineAStepsHandlerSaw.Instant - deadline.Instant;

      //A step carries the time that remained when it was sent, and its receiver counts that from when it arrived: never
      //earlier than the caller's deadline, and later by the time the step was on its way.
      static bool IsOnlyTheTimeTheStepWasOnItsWay(TimeSpan later) => later >= TimeSpan.Zero && later < TimeSpan.FromSeconds(2);
   }

   [PCT] public async Task an_omitted_deadline_is_five_minutes_from_the_callers_entry()
   {
      var before = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeMilliseconds();
      var call = _client.Navigator.GetAsync(new GreetingTuery { Name = "default" });
      var held = _server.Call("default");
      try
      {
         var instant = (await held.Entered.Task.WaitAsync(Patience)).Instant.ToUnixTimeMilliseconds();
         (instant >= before && instant <= DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeMilliseconds()).Must().BeTrue();
      }
      finally { held.Release.TrySetResult(); }
      await call.WaitAsync(Patience);
   }

   [PCT] public async Task cancellation_while_waiting_for_capacity_on_a_framed_connection_is_proven_before_execution()
   {
      if(!TheTransportIsAFramedConnectionTransport) return;
      var names = Enumerable.Range(1, 64).Select(id => $"occupies-{id}").ToArray();
      var holding = names.Select(name => _client.Navigator.GetAsync(new GreetingTuery { Name = name })).ToArray();
      try
      {
         await Task.WhenAll(names.Select(name => _server.Call(name).Entered.Task)).WaitAsync(Patience);
         using var caller = new CancellationTokenSource();
         var waiting = _client.Navigator.PostAsync(RegisterGreeterTommand.Create("waiting"), caller.Token);
         await caller.CancelAsync();
         var cancellation = (await InvokingAsync(() => waiting.WaitAsync(Patience)).Must().ThrowAsync<RemoteCallCanceledException>()).Which;
         cancellation.MayHaveExecuted.Must().BeFalse();
         _server.Posts.Must().Be(0);
      }
      finally { _server.ReleaseAll(); }
      await Task.WhenAll(holding).WaitAsync(Patience);
   }
}
