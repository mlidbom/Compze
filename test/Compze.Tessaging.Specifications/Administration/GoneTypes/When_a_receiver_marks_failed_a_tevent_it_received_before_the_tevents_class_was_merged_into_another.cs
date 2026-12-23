using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Receiver stops while it still retries a <see cref="PatronArrived"/>. When it starts again, that class has been merged into<br/>
/// <see cref="RegularArrived"/>, and it gives up on the tevent.</summary>
public class When_a_receiver_marks_failed_a_tevent_it_received_before_the_tevents_class_was_merged_into_another : RestartedReceiverSpecification
{
   readonly PatronArrived _tevent = new() { Name = "Ada" };
   RetryPolicy _retryPolicy = RetryPolicy.RetryForever;
   FailedTessagesPage<RegularArrived> _byType = null!;

   protected override RetryPolicy ReceiversRetryPolicy => _retryPolicy;

   protected override async Task InitializeAsyncInternal()
   {
      await StartWithSenderAsync();
      await PublishAsync(_tevent);
      await NextFailedHandlingAttemptAsync();

      _retryPolicy = RetryPolicy.GiveUpAfter(TimeSpan.Zero);
      await RestartReceiverAsync(MergedTeventMappings.BuildMerged());
      await NextNewMarkAsync();
      _byType = await Administration.GetAsync(EndpointAdministration.FailedTessagesOf<RegularArrived>());
   }

   [PCT] public void the_receiver_lists_it_by_the_class_it_was_merged_into() => _byType.FailedTessages.Select(it => it.Tessage.Name).Must().SequenceEqual(["Ada"]);
}
