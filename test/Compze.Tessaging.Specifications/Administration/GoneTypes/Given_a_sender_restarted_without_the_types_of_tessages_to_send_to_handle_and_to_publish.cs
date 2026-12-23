using Compze.Must;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender publishes a tevent while its receivers are down, schedules another, and sends itself a tommand it fails to handle. It is<br/>
/// then started without the types of all three.</summary>
public class Given_a_sender_restarted_without_the_types_of_tessages_to_send_to_handle_and_to_publish : RestartedSenderSpecification
{
   string _refusal = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await Receiver.StopAsync();
      await OtherReceiver.StopAsync();
      await PublishAsync(Number(1));
      await ScheduleAsync(Number(2), days: 1);
      await SendUnhandleableTommandToSenderAsync();
      _refusal = await StartRefusedAsync(AvailableTypes.Tapi);
   }

   [PCT] public void one_failure_names_them_all() =>
      _refusal.Must().Contain($"""
                               Tessages to send:
                               - Compze.Tessaging.TessageBus.PublisherTevent<{typeof(NumberedExactlyOnceTevent).FullName}>: 1 to the endpoint Receiver
                               - Compze.Tessaging.TessageBus.PublisherTevent<{typeof(NumberedExactlyOnceTevent).FullName}>: 1 to the endpoint {OtherReceiver.Id}

                               Received tessages to handle:
                               - Compze.Tessaging.Specifications.Administration.GoneTypes.Library.ArchiveTommand<Compze.Tessaging.Specifications.Administration.GoneTypes.Library.Book>: 1

                               Scheduled tevents to publish:
                               - {typeof(NumberedExactlyOnceTevent).FullName}: 1

                               """.ReplaceLineEndings());

   [PCT] public async Task its_sql_deletes_them_all_and_the_sender_starts()
   {
      ExecuteSqlOf(_refusal).Must().SequenceEqual([2, 1, 1, 1]);
      await StartAsync(AvailableTypes.Tapi);
      await PublishAsync(Guest("Ada"));
      (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
      (await OtherReceiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
   }
}
