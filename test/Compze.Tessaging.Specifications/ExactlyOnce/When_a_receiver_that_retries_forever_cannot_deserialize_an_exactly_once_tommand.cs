using Compze.Must;
using Compze.Tessaging.Administration;
using Compze.Tessaging.Endpoints.ExactlyOnce;
using Compze.Tests.Infrastructure.XUnit;
using Compze.Threading;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.ExactlyOnce;

///<summary>The Sender sends the Receiver a tommand it can't deserialize, and then one it can. The Receiver's retry policy is<br/>
/// <see cref="RetryPolicy.RetryForever"/>, which keeps the order whatever it costs the tessages behind a failing one: the tommand<br/>
/// keeps its place, for a deployment that can read it to handle it in its turn, and is tried again. The host is disposed once<br/>
/// two tries of it have failed, without waiting for its endpoints to come to rest.</summary>
public class When_a_receiver_that_retries_forever_cannot_deserialize_an_exactly_once_tommand() : ExactlyOnceSenderAndReceiverSpecification(RetryPolicy.RetryForever)
{
   IReadOnlyList<string> _kindsOfTheAdministrationTeventsObserved = [];
   IReadOnlyList<int> _tommandsHandled = [];

   protected override async Task InitializeAsyncInternal()
   {
      await StartHostAsync();
      await SendAsync(NumberedExactlyOnceTommand.WhichNoEndpointCanDeserialize(1));
      await SendAsync(2);
      await AdministrationTeventsGate.AwaitPassedThroughCountEqualToAsync(2, timeout: WaitTimeout.Seconds(30));
      _kindsOfTheAdministrationTeventsObserved = KindsOfTheAdministrationTeventsTheReceiverObserved;
      _tommandsHandled = HandledTommandNumbers;
      await DisposeHostWithoutWaitingForItsEndpointsToBeAtRestAsync();
   }

   [PCT] public void the_receiver_tries_it_again_rather_than_marking_it_failed() =>
      _kindsOfTheAdministrationTeventsObserved.Must().SequenceEqual([nameof(ITessageTryFailed), nameof(ITessageTryFailed)]);
   [PCT] public void the_second_tommand_waits_behind_it() => _tommandsHandled.Must().BeEmpty();
}
