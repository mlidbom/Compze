using Compze.Must;
using Compze.Tessaging.Endpoints;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications;

///<summary>A send or a call that waits for an endpoint to be discovered, and would wait for an hour if its own endpoint's stop didn't end it.</summary>
static class StopEndedWait
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

   ///<summary>Waits for the endpoint's stop to end <paramref name="wait"/>, and returns what it failed with. Fails if the stop hasn't within 30<br/>
   /// seconds.</summary>
   internal static async Task<Exception> GetFailureAsync(Task wait)
   {
      await wait.WaitAsync(TestTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      wait.IsCompleted.Must().BeTrue();
      return (await InvokingAsync(() => wait).Must().ThrowAsync<Exception>()).Which;
   }

   ///<summary>Waits for the stop of <paramref name="endpoint"/> to end the endpoint's discovery of other endpoints. The stop has done so before the<br/>
   /// endpoint gives up its address.</summary>
   internal static async Task AwaitDiscoveryEndedAsync(Endpoint endpoint)
   {
      using var timeout = new CancellationTokenSource(TestTimeout);
      while(endpoint.Address != null) await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
   }
}
