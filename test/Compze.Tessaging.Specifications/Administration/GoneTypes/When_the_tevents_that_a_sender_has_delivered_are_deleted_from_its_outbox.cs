using Compze.Internals.Sql.Common.Commands;
using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender's receivers have received all it has published. An outbox still stores the last tevent that each receiver received, since the<br/>
/// next one declares it as its predecessor. Someone deletes it, as the error of a migration of a domain database's serialized data suggests for<br/>
/// tessages that are delivered and whose type is no longer mapped. The Sender is then started without the type, and publishes more.</summary>
public class When_the_tevents_that_a_sender_has_delivered_are_deleted_from_its_outbox : RestartedSenderSpecification
{
   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await PublishAsync(Number(1), Number(2));
      await AwaitNoTessagesInFlightAsync();
      (await Receiver.NextHandledAsync(2)).Must().SequenceEqual(["tevent 1", "tevent 2"]);
      (await OtherReceiver.NextHandledAsync(2)).Must().SequenceEqual(["tevent 1", "tevent 2"]);
      await StopHostAsync();

      EmptyTheOutbox();
      await StartAsync(AvailableTypes.Tapi);
      await PublishAsync(Guest("Ada"), Guest("Grace"));
   }

   ///<summary>The Sender's tables are the first set in its database: it is the endpoint built first there.</summary>
   void EmptyTheOutbox()
   {
      using var connection = Database.OpenConnection();
      using var command = connection.CreateCommand();
      command.SetCommandText("DELETE FROM E1_OutboxTessageDispatching").ExecuteNonQuery().Must().NotBe(0);
      command.SetCommandText("DELETE FROM E1_OutboxTessages").ExecuteNonQuery().Must().NotBe(0);
   }

   [PCT] public async Task the_receiver_receives_what_the_sender_publishes_afterwards_once_and_in_order() =>
      (await Receiver.NextHandledAsync(2)).Must().SequenceEqual(["Ada", "Grace"]);

   [PCT] public async Task the_other_receiver_receives_what_the_sender_publishes_afterwards_once_and_in_order() =>
      (await OtherReceiver.NextHandledAsync(2)).Must().SequenceEqual(["Ada", "Grace"]);
}
