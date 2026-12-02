using Compze.Internals.SystemCE.ThreadingCE.TasksCE;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.NamedPipes;

///<summary>The execution slots of one client instance survive reconnects until all of its connections have finished.</summary>
sealed class NamedPipeServerPeer : IDisposable
{
   public void Dispose() => Reader.Dispose();

   internal int Connections { get; set; }
   internal SemaphoreSlim Reader { get; } = new(1, 1);
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   int _executing;
   bool _bestEffortExecuting;

   internal async Task<bool> TryExecuteAsync(bool bestEffort, Func<Task> dispatch, CancellationToken admissionToken)
   {
      try
      {
         await _state.UpdateWhenAsync(() => _executing < NamedPipeFraming.Window && (!bestEffort || !_bestEffortExecuting), () =>
         {
            _executing++;
            if(bestEffort) _bestEffortExecuting = true;
         }, admissionToken).caf();
      }
      catch(OperationCanceledException) when(admissionToken.IsCancellationRequested) { return false; }
      try
      {
         if(admissionToken.IsCancellationRequested) return false;
         await dispatch().caf();
         return true;
      }
      finally
      {
         _state.Update(() =>
         {
            _executing--;
            if(bestEffort) _bestEffortExecuting = false;
         });
      }
   }
}
