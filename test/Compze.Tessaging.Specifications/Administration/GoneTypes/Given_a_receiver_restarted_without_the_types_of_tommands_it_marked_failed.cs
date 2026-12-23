using Compze.Abstractions;
using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Must;
using Compze.Contracts;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageBus;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.AbstractionsOnlyTapi;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

using BookArchive = Library.ArchiveTommand<Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, Dictionary<string, List<Library.Book>[]>>>>>>;

///<summary>The Receiver marks two tommands and then a tevent failed, and is started again with the tevent's type and without the tommands' types.</summary>
public class Given_a_receiver_restarted_without_the_types_of_tommands_it_marked_failed : RestartedReceiverSpecification
{
   readonly NumberedExactlyOnceTommand _tommand = new(1);
   readonly BookArchive _genericTommand = new();
   readonly GuestArrived _tevent = new() { Name = "Ada" };

   ///<summary>What the Receiver listed while its code had every type.</summary>
   IReadOnlyList<FailedTessageResource> _listedWithTypes = null!;
   IReadOnlyList<FailedTessageResource> _listedWithoutTypes = null!;
   readonly List<ITessageMarkedFailed> _marksObservedOnRestart = [];

   protected override async Task InitializeAsyncInternal()
   {
      await StartWithSenderAsync();
      await SendAsync(_tommand);
      await SendAsync(_genericTommand);
      await PublishAsync(_tevent);
      for(var tessage = 0; tessage < 3; tessage++) await NextNewMarkAsync();
      _listedWithTypes = await ListFailedTessagesAsync();

      await RestartReceiverAsync(AvailableTypes.Tapi);
      for(var tessage = 0; tessage < 3; tessage++) _marksObservedOnRestart.Add(await NextMarkAsync());
      _listedWithoutTypes = await ListFailedTessagesAsync();
      await ActAfterRestartAsync();
   }

   ///<summary>What a specification does once the Receiver runs without the tommands' types.</summary>
   protected virtual Task ActAfterRestartAsync() => Task.CompletedTask;

   [PCT] public void the_receiver_runs() => Receiver.IsRunning.Must().BeTrue();
   [PCT] public void the_receiver_lists_all_three_tessages() => _listedWithoutTypes.Select(it => it.Id).Must().SequenceEqual([_tommand.Id, _genericTommand.Id, _tevent.Id]);
   [PCT] public void the_tommand_is_listed_under_the_name_its_type_had() => _listedWithoutTypes[0].TessageTypeName.Must().Be(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
   [PCT] public void every_tessage_is_listed_under_the_type_name_it_had_before_the_restart() =>
      _listedWithoutTypes.Select(it => it.TessageTypeName).Must().SequenceEqual(_listedWithTypes.Select(it => it.TessageTypeName));
   [PCT] public void every_tessage_is_listed_with_the_body_it_had_before_the_restart() =>
      _listedWithoutTypes.Select(it => it.Body).Must().SequenceEqual(_listedWithTypes.Select(it => it.Body));
   [PCT] public void every_tessage_had_a_retry_before_the_restart() => _listedWithTypes.Must().Satisfy(them => them.All(it => it.Retry != null));
   [PCT] public void only_the_tevent_has_a_retry() => _listedWithoutTypes.Where(it => it.Retry != null).Select(it => it.Id).Must().SequenceEqual([_tevent.Id]);

   [PCT] public void the_receivers_observer_observes_every_mark_again() => _marksObservedOnRestart.Select(it => it.TessageId).Must().SequenceEqual([_tommand.Id, _genericTommand.Id, _tevent.Id]);
   [PCT] public void each_mark_has_the_type_name_the_receiver_lists() =>
      _marksObservedOnRestart.Select(it => it.TessageTypeName).Must().SequenceEqual(_listedWithoutTypes.Select(it => it.TessageTypeName));
   [PCT] public void only_the_tevents_mark_has_its_tessage() => _marksObservedOnRestart.OfType<ITessageMarkedFailed<ITessage>>().Select(it => it.TessageId).Must().SequenceEqual([_tevent.Id]);

   public class when_looking_up_tessages_by_type_and_by_id : Given_a_receiver_restarted_without_the_types_of_tommands_it_marked_failed
   {
      FailedTessagesPage<ITessage> _everyTessageByType = null!;
      Option<FailedTessageResource> _byId = null!;
      Option<FailedTessageResource<ITessage>> _byIdAndType = null!;

      protected override async Task ActAfterRestartAsync()
      {
         _everyTessageByType = await Administration.GetAsync(EndpointAdministration.FailedTessagesOf<ITessage>());
         _byId = await Administration.GetAsync(EndpointAdministration.FailedTessageWithId(_tommand.Id));
         _byIdAndType = await Administration.GetAsync(EndpointAdministration.FailedTessageWithId<ITessage>(_tommand.Id));
      }

      [PCT] public void the_receiver_lists_only_the_tevent_by_type() => _everyTessageByType.FailedTessages.Select(it => it.Id).Must().SequenceEqual([_tevent.Id]);
      [PCT] public void the_tommand_is_found_by_id() => ((Option<FailedTessageResource>.Some)_byId).Value.Id.Must().Be(_tommand.Id);
      [PCT] public void the_tommand_is_not_found_by_id_and_type() => _byIdAndType.Must().BeExactType<Option<FailedTessageResource<ITessage>>.None>();
   }

   public class when_the_retry_the_tommand_had_before_the_restart_is_posted : Given_a_receiver_restarted_without_the_types_of_tommands_it_marked_failed
   {
      Exception _failure = null!;
      FailedTessageResource _listedAfterRetry = null!;

      protected override async Task ActAfterRestartAsync()
      {
         _failure = (await InvokingAsync(() => Administration.PostAsync(_listedWithTypes[0].Retry._assert().NotNull())).Must().ThrowAsync<InvalidOperationException>()).Which;
         _listedAfterRetry = (await ListFailedTessagesAsync())[0];
      }

      [PCT] public void the_post_fails_naming_the_tessage() => _failure.Message.Must().Contain(_tommand.Id.ToString());
      [PCT] public void the_post_fails_naming_the_tessages_type() => _failure.Message.Must().Contain(typeof(NumberedExactlyOnceTommand).GetFullNameCompilable());
      [PCT] public void the_tommand_is_still_marked_failed() => _listedAfterRetry.Id.Must().Be(_tommand.Id);
      [PCT] public void its_mark_is_the_one_it_had() => _listedAfterRetry.MarkedFailedAt.Must().Be(_listedWithTypes[0].MarkedFailedAt);
      [PCT] public void the_receiver_runs_on() => Receiver.IsRunning.Must().BeTrue();
   }

   public class when_the_receiver_is_restarted_with_the_types_again : Given_a_receiver_restarted_without_the_types_of_tommands_it_marked_failed
   {
      IReadOnlyList<FailedTessageResource> _listedWithTypesAgain = null!;
      IReadOnlyList<FailedTessageResource> _listedAfterRetries = null!;
      readonly List<ITessageMarkedFailed> _marksObservedWithTypesAgain = [];
      readonly List<TessageId> _handled = [];

      protected override async Task ActAfterRestartAsync()
      {
         HandlingSucceeds = true;
         await RestartReceiverAsync(AvailableTypes.All);
         for(var tessage = 0; tessage < 3; tessage++) _marksObservedWithTypesAgain.Add(await NextMarkAsync());
         _listedWithTypesAgain = await ListFailedTessagesAsync();
         foreach(var failed in _listedWithTypesAgain)
         {
            await Administration.PostAsync(failed.Retry._assert().NotNull());
            _handled.Add(await NextHandledAsync());
         }

         _listedAfterRetries = await ListFailedTessagesAsync();
      }

      [PCT] public void every_mark_observed_again_has_its_tessage() =>
         _marksObservedWithTypesAgain.OfType<ITessageMarkedFailed<ITessage>>().Select(it => it.TessageId).Must().SequenceEqual([_tommand.Id, _genericTommand.Id, _tevent.Id]);
      [PCT] public void every_tessage_is_listed_under_the_type_name_it_had() =>
         _listedWithTypesAgain.Select(it => it.TessageTypeName).Must().SequenceEqual(_listedWithTypes.Select(it => it.TessageTypeName));
      [PCT] public void retrying_every_tessage_has_the_receiver_handle_them_all() => _handled.Must().SequenceEqual([_tommand.Id, _genericTommand.Id, _tevent.Id]);
      [PCT] public void the_receiver_then_lists_no_failed_tessage() => _listedAfterRetries.Must().BeEmpty();
   }
}
