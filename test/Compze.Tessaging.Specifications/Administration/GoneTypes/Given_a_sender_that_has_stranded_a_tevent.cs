using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender publishes a tevent while the OtherReceiver is down, which comes back no longer handling the tevent's type. So the Sender<br/>
/// strands the tevent: it never sends it.</summary>
public abstract class Given_a_sender_that_has_stranded_a_tevent : RestartedSenderSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await OtherReceiver.StopAsync();
      await PublishAsync(Number(1));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["tevent 1"]);

      OtherReceiver.HandlesSpecificationTypes = false;
      await StartAsync(AvailableTypes.All);
      await PublishAsync(Guest("Ada"));
      await AwaitNoTessagesInFlightAsync();
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
      (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]); //The Sender strands what a receiver no longer handles before it sends it anything.
   }

   public class when_the_sender_is_restarted_without_the_tevents_type : Given_a_sender_that_has_stranded_a_tevent
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await StartAsync(AvailableTypes.Tapi);
         await PublishAsync(Guest("Grace"));
      }

      [PCT] public async Task the_receiver_receives_what_it_publishes() => (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
      [PCT] public async Task the_other_receiver_receives_what_it_publishes() => (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
   }

   public class when_the_sender_is_restarted_without_the_tevents_type_while_another_of_the_type_waits : Given_a_sender_that_has_stranded_a_tevent
   {
      RejectedStart _rejectedStart = null!;

      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await Receiver.StopAsync();
         await PublishAsync(Number(2));
         _rejectedStart = await StartRejectedAsync(AvailableTypes.Tapi);
      }

      [PCT] public void the_failure_names_the_receiver_that_the_other_waits_for() => _rejectedStart.Message.Must().Contain($": 1 to the endpoint Receiver{Environment.NewLine}");
      [PCT] public void the_failure_does_not_name_the_receiver_of_the_stranded_tevent() => _rejectedStart.Message.Must().NotContain(OtherReceiver.Id.ToString());

      public class and_the_sql_of_the_failure_has_been_executed_and_the_sender_restarted : when_the_sender_is_restarted_without_the_tevents_type_while_another_of_the_type_waits
      {
         IReadOnlyList<int> _deletedRows = null!;

         protected override async Task InitializeAsyncInternal()
         {
            await base.InitializeAsyncInternal();
            _deletedRows = _rejectedStart.ExecuteDeletionSql(Database);
            await StartAsync(AvailableTypes.Tapi);
            await PublishAsync(Guest("Grace"));
         }

         [PCT] public void the_sql_deleted_only_the_tevent_that_waited_and_its_delivery() => _deletedRows.Must().SequenceEqual([1, 1]);
         [PCT] public async Task the_receiver_receives_what_the_sender_publishes_afterwards() => (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
         [PCT] public async Task the_other_receiver_receives_what_the_sender_publishes_afterwards() => (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
      }
   }
}
