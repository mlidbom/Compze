using Compze.Must;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender publishes tevents of two types, and sends a tommand, while its receivers are down. It is then started without the types of<br/>
/// the tommand and of one of the tevents.</summary>
public class Given_a_sender_restarted_without_the_types_of_tessages_it_has_yet_to_send : RestartedSenderSpecification
{
   RejectedStart _rejectedStart = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await PublishAsync(Guest("Ada"));
      await AwaitNoTessagesInFlightAsync();
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
      (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);

      await Receiver.StopAsync();
      await OtherReceiver.StopAsync();
      await PublishAsync(Number(1), Number(2), Guest("Grace"));
      await SendAsync(new NumberedExactlyOnceTommand(3));
      _rejectedStart = await StartRejectedAsync(AvailableTypes.Tapi);
   }

   [PCT] public void the_sender_does_not_start() => Sender.IsRunning.Must().BeFalse();

   [PCT] public void the_failure_says_how_many_tessages_of_each_type_that_is_gone_wait_for_each_receiver()
   {
      var tevent = $"Compze.Tessaging.TessageBus.PublisherTevent<{typeof(NumberedExactlyOnceTevent).FullName}>";
      _rejectedStart.Message.Must().Contain($"- {tevent}: 2 to the endpoint Receiver{Environment.NewLine}")
                    .Contain($"- {tevent}: 2 to the endpoint {OtherReceiver.Id}{Environment.NewLine}")
                    .Contain($"- {typeof(NumberedExactlyOnceTommand).FullName}: 1 to the endpoint Receiver{Environment.NewLine}");
   }

   [PCT] public void the_failure_does_not_name_the_type_that_is_not_gone() => _rejectedStart.Message.Must().NotContain(typeof(GuestArrived).FullName!);

   public class when_the_sender_is_restarted_with_the_types_again : Given_a_sender_restarted_without_the_types_of_tessages_it_has_yet_to_send
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartAsync(AvailableTypes.All);
      }

      [PCT] public async Task the_receiver_receives_all_that_waited_for_it_in_order() =>
         (await Receiver.NextHandledAsync(4)).Must().SequenceEqual(["tevent 1", "tevent 2", "Grace", "tommand 3"]);

      [PCT] public async Task the_other_receiver_receives_all_that_waited_for_it_in_order() =>
         (await OtherReceiver.NextHandledAsync(3)).Must().SequenceEqual(["tevent 1", "tevent 2", "Grace"]);
   }

   public class when_the_sql_of_the_failure_has_been_executed_and_the_sender_restarted : Given_a_sender_restarted_without_the_types_of_tessages_it_has_yet_to_send
   {
      IReadOnlyList<int> _deletedRows = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         _deletedRows = _rejectedStart.ExecuteDeletionSql(Database);
         await StartAsync(AvailableTypes.Tapi);
         await PublishAsync(Guest("Hedy"), Guest("Katherine"));
      }

      [PCT] public void the_sql_deleted_the_five_deliveries_of_the_types_that_are_gone_and_their_three_tessages() => _deletedRows.Must().SequenceEqual([5, 3]);

      [PCT] public async Task the_receiver_receives_the_other_tessage_that_waited_for_it_and_those_published_since_in_order() =>
         (await Receiver.NextHandledAsync(3)).Must().SequenceEqual(["Grace", "Hedy", "Katherine"]);

      [PCT] public async Task the_other_receiver_receives_the_other_tessage_that_waited_for_it_and_those_published_since_in_order() =>
         (await OtherReceiver.NextHandledAsync(3)).Must().SequenceEqual(["Grace", "Hedy", "Katherine"]);
   }
}
