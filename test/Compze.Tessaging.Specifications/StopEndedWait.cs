using Compze.Must;
using static Compze.Must.MustActions;

namespace Compze.Tessaging.Specifications;

///<summary>A send or a call that waits for an endpoint to be discovered, and would wait for an hour if its own endpoint's stop didn't end it.<br/>
/// That it has ended tells a specification that the stop has ended the endpoint's discovery of other endpoints.</summary>
static class StopEndedWait
{
   static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(30);

   ///<summary>Waits for the endpoint's stop to end <paramref name="wait"/>, and returns what it failed with. Fails if the stop hasn't within 30<br/>
   /// seconds: the endpoint then still discovers other endpoints.</summary>
   internal static async Task<Exception> GetFailureAsync(Task wait)
   {
      await wait.WaitAsync(TestTimeout).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
      wait.IsCompleted.Must().BeTrue();
      return (await InvokingAsync(() => wait).Must().ThrowAsync<Exception>()).Which;
   }
}
