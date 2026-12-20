using System.Collections.Immutable;
using Compze.Threading;

namespace Compze.Tests.Infrastructure.Threading;

///<summary>What something under specification did, as short descriptions, in the order it did them, such as what a subscriber's<br/>
/// handlers did, recorded from whichever threads they ran on. A specification waits for a happening, and asserts on the order.</summary>
public sealed class Happenings(TimeSpan timeout)
{
   readonly TimeSpan _timeout = timeout;
   readonly IAwaitableMonitor _monitor = IAwaitableMonitor.New();
   readonly List<string> _happened = [];

   public void Add(string happening) => _monitor.Update(() => _happened.Add(happening));

   ///<summary>A copy of what happened so far.</summary>
   public ImmutableArray<string> SoFar => _monitor.Read(() => _happened.ToImmutableArray());

   ///<summary>Waits until <paramref name="happening"/> has happened <paramref name="times"/> times, and throws, saying what<br/>
   /// happened instead, when that takes longer than the timeout specified at construction.</summary>
   public async Task AwaitAsync(string happening, int times = 1)
   {
      if(!await _monitor.TryAwaitAsync(() => _happened.Count(it => it == happening) >= times, waitTimeout: new WaitTimeout(_timeout)))
         throw new TimeoutException($"Waited {_timeout} for '{happening}' to happen {times} time(s). What happened: {string.Join(", ", SoFar)}");
   }

   ///<summary>Gives <paramref name="happening"/> <paramref name="time"/> to happen, which it must not: what a specification waits<br/>
   /// for before it lets happen what <paramref name="happening"/> must wait for, so that something that doesn't wait shows it.</summary>
   public async Task WaitForPossibleOccurrenceAsync(string happening, TimeSpan time) =>
      await _monitor.TryAwaitAsync(() => _happened.Contains(happening), waitTimeout: new WaitTimeout(time));
}
