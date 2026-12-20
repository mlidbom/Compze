using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.TessageBus;
using Compze.Tests.Common.Tessaging.Given_a_backend_endpoint_with_a_tommand_tevent_and_tuery_handler;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading.Testing;
using static Compze.Must.MustActions;

namespace Compze.Tests.Integration.Hosting;

public abstract class Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint : EndpointHostTestBase
{
   IThreadGate Handler => MyExactlyOnceTommandHandledByTheRemoteEndpointHandlerThreadGate;

   protected override async Task InitializeAsyncInternal()
   {
      await base.InitializeAsyncInternal();
      Handler.Close();
      await SendTommandAsync();
      await Handler.AwaitQueueLengthEqualToAsync(1);
   }

   Task SendTommandAsync() => BackendEndPoint.ServiceLocator.Resolve<IIndependentTommandSender>().SendAsync(new MyExactlyOnceTommandHandledByTheRemoteEndpoint());

   public class when_the_specification_awaits_no_tessages_in_flight : Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint
   {
      bool _waitCompletedWhileBlocked;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         var wait = Host.AwaitNoTessagesInFlightAsync();
         _waitCompletedWhileBlocked = wait.IsCompleted;
         Handler.Open();
         await wait;
      }

      [PCT] public void the_wait_does_not_end_while_the_tommand_is_held() => _waitCompletedWhileBlocked.Must().BeFalse();
      [PCT] public void the_tommand_has_been_handled_when_the_wait_ends() => Handler.Passed.Must().Be(1);
   }

   public class when_the_wait_for_no_tessages_in_flight_times_out : Given_a_testing_host_with_a_tommand_held_in_its_receiving_endpoint
   {
      Exception _timeout = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _timeout = (await InvokingAsync(() => Host.AwaitNoTessagesInFlightAsync(TimeSpan.FromMilliseconds(100))).Must().ThrowAsync<Exception>()).Which;
         Handler.Open();
         await Host.AwaitNoTessagesInFlightAsync();
         await SendTommandAsync();
         await Host.AwaitNoTessagesInFlightAsync();
      }

      [PCT] public void the_exception_identifies_the_endpoint_still_handling_the_tommand() => _timeout.Message.Must().Contain(RemoteEndpointDeclaration.Id.ToString());
      [PCT] public void the_same_endpoints_handle_that_tommand_and_another_one_in_two_later_waits() => Handler.Passed.Must().Be(2);
   }
}
