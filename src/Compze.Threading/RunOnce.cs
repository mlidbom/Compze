using Compze.Threading.Tasks._private;
using JetBrains.Annotations;

namespace Compze.Threading;

///<summary>Ensures an action runs exactly once, even when called concurrently from multiple threads. Subsequent callers block until the first call completes. If the first call fails, all callers receive the exception.</summary>
public class RunOnce
{
   int _ran;
   readonly TaskCompletionSource _completed = new();
   Exception? _exception;

   ///<summary>Returns true if this is the first call, false for all subsequent calls. Thread-safe.</summary>
   public bool IsFirstCall() => _ran == 0 && Interlocked.CompareExchange(ref _ran, 1, 0) == 0;

   ///<summary>Executes <paramref name="action"/> if this is the first call. Subsequent callers block until the first call completes. If the first call threw, subsequent callers receive the exception wrapped in an <see cref="AggregateException"/>.</summary>
   ///<remarks><paramref name="cancellationToken"/> cancels only a subsequent caller's wait. The first caller always runs <paramref name="action"/>.</remarks>
   public void RunIfFirstCall([InstantHandle]Action action, CancellationToken cancellationToken = default)
   {
      if(IsFirstCall())
      {
         try
         {
            action();
         }
         catch(Exception ex)
         {
            _exception = ex;
            throw;
         }
         finally
         {
            _completed.SetResult();
         }
      } else
      {
         _completed.Task.WaitUntilCompletedOrCancelled(Timeout.InfiniteTimeSpan, cancellationToken);
         if(_exception is not null) throw new AggregateException(_exception);
      }
   }
}
