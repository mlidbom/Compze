using Compze.Must;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender publishes a tevent while the OtherReceiver is down, which comes back no longer handling the tevent's type. So the Sender<br/>
/// strands the tevent: it never sends it.</summary>
public class Given_a_sender_that_has_stranded_a_tevent : RestartedSenderSpecification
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

   [PCT] public async Task it_starts_without_the_tevents_type()
   {
      await StartAsync(AvailableTypes.Tapi);
      await PublishAsync(Guest("Grace"));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
      (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
   }

   [PCT] public async Task while_another_tevent_of_the_type_waits_it_refuses_to_start_without_the_type_and_the_failures_sql_leaves_the_stranded_tevent()
   {
      await Receiver.StopAsync();
      await PublishAsync(Number(2));

      var refusal = await StartRefusedAsync(AvailableTypes.Tapi);
      refusal.Must().Contain($": 1 to the endpoint Receiver{Environment.NewLine}").NotContain(OtherReceiver.Id.ToString());
      ExecuteSqlOf(refusal).Must().SequenceEqual([1, 1]);

      await StartAsync(AvailableTypes.Tapi);
      await PublishAsync(Guest("Grace"));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
      (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Grace"]);
   }
}
