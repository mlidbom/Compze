using Compze.Tessaging.Typermedia;
using Compze.Tests.Infrastructure.XUnit;

#pragma warning disable IDE1006 //Reviewed OK: Test Naming Styles

namespace Compze.Tessaging.Specifications.Typermedia.UnavailableEndpoints;

///<summary>A stopping process closes its connections just before it stops listening, and a tuery can be on its way at that moment. No<br/>
/// specification can hold a stop there, so this one meets the moment by stopping process after process.</summary>
public class When_an_endpoint_is_replaced_repeatedly_while_it_is_asked_tueries_without_a_pause : ReplacedServerSpecification
{
   const int Replacements = 10;

   [PCT] public async Task every_tuery_is_answered()
   {
      using var ending = new CancellationTokenSource();
      Asker[] askers = [
         new(async () => await Navigator.GetAsync(new NumberTuery()), ending.Token),
         new(async () => await Navigator.GetAsync(new NumberTuery()), ending.Token),
         new(() => CallSynchronously(() => Navigator.Get(new NumberTuery())), ending.Token),
         new(() => CallSynchronously(() => Navigator.Get(new NumberTuery())), ending.Token)
      ];
      try
      {
         var running = Server;
         for(var replacement = 0; replacement < Replacements && !askers.Any(it => it.HasFailed); replacement++)
         {
            var stopping = running.Endpoint.StopAsync();
            running = await StartServerInstanceAsync();
            Discovery.Registry.AnnounceEndpointAddress(ServerDeclaration.Id, running.Endpoint.Address!);
            await stopping.WaitAsync(WaitTimeout);
            await AwaitTwoMoreAnswersToEachAsync(askers);
         }
      }
      finally { await ending.CancelAsync(); }

      await ReconcileUntilCompletedAsync(Task.WhenAll(askers.Select(it => it.Asking)));
   }

   ///<summary>Of two more answers, the second is to a tuery that was first asked after this was called: none is asked across two replacements.<br/>
   /// Returns at once when a tuery has failed.</summary>
   async Task AwaitTwoMoreAnswersToEachAsync(IReadOnlyList<Asker> askers)
   {
      var answersAtStart = askers.Select(it => it.Answers).ToArray();
      await ReconcileUntilAsync(() => askers.Any(it => it.HasFailed) || askers.Index().All(it => it.Item.Answers >= answersAtStart[it.Index] + 2));
   }

   ///<summary>Asks one tuery after another until <paramref name="ending"/> is cancelled or one fails.</summary>
   sealed class Asker
   {
      int _answers;
      internal int Answers => Volatile.Read(ref _answers);
      internal Task Asking { get; }
      internal bool HasFailed => Asking.IsFaulted;

      internal Asker(Func<Task> ask, CancellationToken ending) => Asking = Task.Run(async () =>
      {
         while(!ending.IsCancellationRequested)
         {
            await ask();
            Interlocked.Increment(ref _answers);
         }
      }, CancellationToken.None);
   }
}
