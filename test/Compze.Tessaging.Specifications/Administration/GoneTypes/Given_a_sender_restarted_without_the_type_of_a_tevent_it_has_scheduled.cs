using Compze.DependencyInjection;
using Compze.Must;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.TypeIdentifiers;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Sender schedules a tevent of each of two types, and is then started without the type of the first.</summary>
public class Given_a_sender_restarted_without_the_type_of_a_tevent_it_has_scheduled : RestartedSenderSpecification
{
   string _refusal = null!;

   protected override async Task InitializeAsyncInternal()
   {
      await StartAsync(AvailableTypes.All);
      await ScheduleAsync(Number(1), days: 1);
      await ScheduleAsync(Guest("Ada"), days: 2);
      ActBeforeRefusedStart();
      _refusal = await StartRefusedAsync(AvailableTypes.Tapi);
      await ActAfterRefusedStartAsync(_refusal);
   }

   ///<summary>What a specification does before the Sender is started without the type.</summary>
   protected virtual void ActBeforeRefusedStart() {}

   ///<summary>What a specification does once the Sender has refused to start, with the message <paramref name="refusal"/>.</summary>
   protected virtual Task ActAfterRefusedStartAsync(string refusal) => Task.CompletedTask;

   [PCT] public void the_failure_names_the_type_with_how_many_tevents_of_it_are_scheduled() =>
      _refusal.Must().Contain($"Scheduled tevents to publish:{Environment.NewLine}- {typeof(NumberedExactlyOnceTevent).FullName}: 1{Environment.NewLine}{Environment.NewLine}");

   public class when_the_sender_is_restarted_with_the_type_again : Given_a_sender_restarted_without_the_type_of_a_tevent_it_has_scheduled
   {
      protected override async Task ActAfterRefusedStartAsync(string refusal)
      {
         await StartAsync(AvailableTypes.All);
         AdvanceSendersClock(days: 1);
      }

      [PCT] public async Task it_publishes_the_tevent_once_it_is_due() => (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["tevent 1"]);
   }

   public class when_the_sql_of_the_failure_has_been_executed : Given_a_sender_restarted_without_the_type_of_a_tevent_it_has_scheduled
   {
      IReadOnlyList<int> _deletedRows = null!;

      protected override async Task ActAfterRefusedStartAsync(string refusal)
      {
         _deletedRows = ExecuteSqlOf(refusal);
         await StartAsync(AvailableTypes.Tapi);
         AdvanceSendersClock(days: 2);
      }

      [PCT] public void it_deleted_the_scheduled_tevent() => _deletedRows.Must().SequenceEqual([1]);
      [PCT] public async Task the_sender_publishes_the_tevent_of_the_other_type_once_it_is_due() => (await Receiver.NextHandledAsync(1)).Must().SequenceEqual(["Ada"]);
   }

   ///<summary>A version of Compze before this one stored no name of a scheduled tevent's type.</summary>
   public class when_the_database_has_no_name_of_the_type : Given_a_sender_restarted_without_the_type_of_a_tevent_it_has_scheduled
   {
      string _typeId = null!;

      protected override void ActBeforeRefusedStart()
      {
         _typeId = Sender.ServiceLocator.Resolve<ITypeMap>().GetId(typeof(NumberedExactlyOnceTevent)).CanonicalString;
         ExecuteInSendersDatabase($"UPDATE TypeStrings SET TypeString = '{Guid.NewGuid()}, 0' WHERE TypeString = '{_typeId}'").Must().Be(1);
      }

      [PCT] public void the_failure_gives_the_types_id_instead() =>
         _refusal.Must().Contain($"- The type that the earlier version's type mappings map to the ID '{_typeId}': 1{Environment.NewLine}");
   }
}
