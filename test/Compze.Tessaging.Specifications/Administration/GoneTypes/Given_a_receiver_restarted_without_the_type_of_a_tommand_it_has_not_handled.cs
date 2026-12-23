using Compze.Internals.SystemBX.ReflectionBX;
using Compze.Must;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tessaging.Specifications.ExactlyOnce;
using Compze.Tessaging.TessageTypes;
using Compze.Tests.Infrastructure.XUnit;
using static Compze.Must.MustActions;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Administration.GoneTypes;

///<summary>The Receiver stops while it still retries a tommand, whose sender was promised that it would be handled. It is then started without the tommand's type.</summary>
public class Given_a_receiver_restarted_without_the_type_of_a_tommand_it_has_not_handled : RestartedReceiverSpecification
{
   readonly NumberedExactlyOnceTommand _tommand = new(1);
   Exception _startFailure = null!;

   protected override RetryPolicy ReceiversRetryPolicy => RetryPolicy.RetryForever;

   protected override async Task InitializeAsyncInternal()
   {
      await StartWithSenderAsync();
      await SendAsync(_tommand);
      await NextFailedHandlingAttemptAsync();
      _startFailure = (await InvokingAsync(() => RestartReceiverAsync(AvailableTypes.Tapi)).Must().ThrowAsync<Exception>()).Which;
      await ActAfterFailedStartAsync();
   }

   ///<summary>What a specification does once the Receiver has failed to start without the tommand's type.</summary>
   protected virtual Task ActAfterFailedStartAsync() => Task.CompletedTask;

   [PCT] public void the_receiver_does_not_start() => Receiver.IsRunning.Must().BeFalse();
   [PCT] public void the_failure_names_the_tommands_type() => _startFailure.ToString().Must().Contain(typeof(NumberedExactlyOnceTommand).FullName!);

   public class when_the_receiver_is_restarted_with_the_type_again : Given_a_receiver_restarted_without_the_type_of_a_tommand_it_has_not_handled
   {
      TessageId _handled = null!;

      protected override async Task ActAfterFailedStartAsync()
      {
         HandlingSucceeds = true;
         await RestartReceiverAsync(AvailableTypes.All);
         _handled = await NextHandledAsync();
      }

      [PCT] public void the_receiver_handles_the_tommand() => _handled.Must().Be(_tommand.Id);
   }
}
