using Compze.Threading;

namespace Compze.Tessaging._private.Transport;

///<summary>Closing admission and taking responsibility for an execution are mutually exclusive. Draining ends once<br/>
/// each admitted execution has handed its reply to the transport.</summary>
sealed class RequestAdmission
{
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   bool _closed;
   int _active;

   internal bool TryAdmit() => _state.Update(() =>
   {
      if(_closed) return false;
      _active++;
      return true;
   });

   internal void Close() => _state.Update(() => _closed = true);
   internal void FinishedExecution() => _state.Update(() => _active--);
   internal Task AwaitDrainedAsync() => _state.TryAwaitAsync(() => _active == 0);
}
