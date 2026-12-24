using Compze.Internals.Sql.Common.Commands;
using Compze.Must;
using Compze.Tessaging.Specifications.Administration.GoneTypes;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The OtherReceiver receives Ada, and is down as the Sender publishes tevent 1. It comes back no longer subscribing to that tevent's type, so<br/>
/// the Sender strands the tevent. Then it receives Grace and Hedy.</summary>
public class When_a_sender_delivers_more_after_a_tevent_that_it_has_stranded : RestartedSenderSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await PublishAsync(Guest("Ada"));
      (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
      await OtherReceiver.StopAsync();
      await PublishAsync(Number(1));

      OtherReceiver.HandlesSpecificationTypes = false;
      await StartAsync(AvailableTypes.All);
      await PublishAsync(Guest("Grace"), Guest("Hedy"));
      (await OtherReceiver.NextHandledAsync(2)).Must().SequenceEqual(["Grace", "Hedy"]);
   }

   [PCT] public async Task the_outbox_stores_only_the_stranded_tevent_and_the_last_one_received() =>
      await AwaitOutboxCleanupLeavingAsync(OtherReceiver, "2 stranded", "4 received");

   ///<summary>The three tevents that the version before 0.111.0-alpha would have left: it deleted nothing after a stranded tevent.</summary>
   public class and_it_starts_with_received_tevents_that_an_earlier_version_left_after_the_stranded_one : When_a_sender_delivers_more_after_a_tevent_that_it_has_stranded
   {
      protected override async Task InitializeAsyncInternal()
      {
         await base.InitializeAsyncInternal();
         await AwaitOutboxCleanupLeavingAsync(OtherReceiver, "2 stranded", "4 received");
         await StopHostAsync();
         LeaveReceivedTevent(sequenceNumber: 3);
         Database.ReadDeliveriesTo(OtherReceiver.Id).Must().SequenceEqual(["2 stranded", "3 received", "4 received"]);

         await StartAsync(AvailableTypes.All);
         await PublishAsync(Guest("Mary"));
      }

      ///<summary>Stores a copy of the tevent with number 4 with the number <paramref name="sequenceNumber"/>.</summary>
      void LeaveReceivedTevent(long sequenceNumber)
      {
         var id = Guid.NewGuid();
         var original = $"WHERE d.EndpointId = '{OtherReceiver.Id.Value}' AND d.DeliveryStreamSequenceNumber = 4";
         using var connection = Database.OpenConnection();
         foreach(var sql in (string[])[
                    $"INSERT INTO E1_OutboxTessages (TypeId, TessageId, SerializedTessage) SELECT t.TypeId, '{id}', t.SerializedTessage FROM E1_OutboxTessages t INNER JOIN E1_OutboxTessageDispatching d ON d.TessageId = t.TessageId {original}",
                    $"INSERT INTO E1_OutboxTessageDispatching (TessageId, EndpointId, DeliveryStreamSequenceNumber, IsReceived, IsStranded) SELECT '{id}', d.EndpointId, {sequenceNumber}, d.IsReceived, d.IsStranded FROM E1_OutboxTessageDispatching d {original}"])
         {
            using var command = connection.CreateCommand();
            command.SetCommandText(sql).ExecuteNonQuery().Must().Be(1);
         }
      }

      [PCT] public async Task the_next_tevent_received_has_the_outbox_delete_them() => await AwaitOutboxCleanupLeavingAsync(OtherReceiver, "2 stranded", "5 received");
      [PCT] public async Task the_receiver_receives_the_next_tevent_alone() => (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Mary"]);
   }
}
