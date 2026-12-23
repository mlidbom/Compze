using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender publishes a tevent while the OtherReceiver is down. The Receiver receives it. The Sender is then started without its type.</summary>
public class Given_a_sender_restarted_without_the_type_of_a_tevent_that_only_one_of_its_receivers_has_received : RestartedSenderSpecification
{
   string _refusal = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await OtherReceiver.StopAsync();
      await PublishAsync(Number(1));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["tevent 1"]);
      //Published after it, so once this is on its way, the Sender has recorded that the Receiver received the first.
      await PublishAsync(Guest("Ada"));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
      _refusal = await StartRefusedAsync(AvailableTypes.Tapi);
   }

   [PCT] public void the_failure_says_only_that_it_waits_for_the_receiver_that_has_not_received_it() =>
      _refusal.Must().Contain($": 1 to the endpoint {OtherReceiver.Id}{Environment.NewLine}").NotContain("to the endpoint Receiver");

   [PCT] public async Task its_sql_deletes_only_the_delivery_that_waits_and_both_receivers_receive_what_follows()
   {
      ExecuteSqlOf(_refusal).Must().SequenceEqual([1, 0]);
      await StartAsync(AvailableTypes.Tapi);
      await PublishAsync(Guest("Grace"));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
      (await OtherReceiver.NextHandledAsync(2)).Must().SequenceEqual(["Ada", "Grace"]);
   }
}
