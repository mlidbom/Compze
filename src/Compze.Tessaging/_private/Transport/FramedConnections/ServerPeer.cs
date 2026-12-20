using Compze.Threading.Tasks;
using Compze.Threading;

namespace Compze.Tessaging._private.Transport.FramedConnections;

///<summary>What a server retains of one client instance across its connections: the instance's execution slots, which<br/>
/// survive reconnects until all of its connections have finished, the slot of its one reader, and which of its<br/>
/// connections is the newest. The server retains it for as long as the instance is present (<see cref="IClientInstancePresence"/>).</summary>
sealed class ServerPeer : IClientInstancePresence, IDisposable
{
   readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);
   public Task Ended => _ended.Task;

   ///<summary>Called when the server removes this client instance: its last connection has closed and what the server read<br/>
   /// from its connections has finished executing. That ends its presence.</summary>
   public void Dispose()
   {
      Reader.Dispose();
      _ended.TrySetResult();
   }

   internal int Connections { get; set; }

   ///<summary>Held by the one connection of the client instance whose requests the server reads. A connection takes it<br/>
   /// only once the reader before it has stopped, so what that reader admitted, it admitted before anything the next<br/>
   /// connection carries.</summary>
   internal SemaphoreSlim Reader { get; } = new(1, 1);
   readonly IAwaitableMonitor _state = IAwaitableMonitor.New();
   int _executing;
   bool _bestEffortExecuting;
   ulong _newestConnectionNumber;
   ServerConnection? _newestConnection;

   ///<summary>Makes <paramref name="connection"/> the client instance's newest connection, and closes the one it<br/>
   /// supersedes, when <paramref name="connectionNumber"/> is higher than that of every connection the instance has<br/>
   /// had here. False for a straggler, a connection the instance opened before its newest one, which changes nothing<br/>
   /// here: the caller closes it.</summary>
   ///<remarks>A client instance maintains one connection to a server, so a higher number says that the client has given the<br/>
   /// older connection up. The server may not have detected the disconnect: over TCP its end outlives the client's whenever the client's<br/>
   /// close could not reach it. The superseded connection's reader stops as when its client is gone, and only then<br/>
   /// releases <see cref="Reader"/> to the new one.<br/>
   /// Arrival order cannot distinguish the two cases: a client can give a connection up while opening it and open<br/>
   /// another, and the first one's introduction can reach the server last.</remarks>
   internal bool TrySupersedeWith(ServerConnection connection, ulong connectionNumber)
   {
      ServerConnection? superseded = null;
      var isNewest = _state.Update(() =>
      {
         if(connectionNumber <= _newestConnectionNumber) return false;
         _newestConnectionNumber = connectionNumber;
         superseded = _newestConnection;
         _newestConnection = connection;
         return true;
      });
      superseded?.Close();
      return isNewest;
   }

   internal async Task<bool> TryExecuteAsync(bool bestEffort, Func<Task> dispatch, CancellationToken admissionToken)
   {
      //refactor: DeliveringPublisherInstances handles one best-effort tevent of a publisher at a time, across all its instances,
      //   which covers this gate of one best-effort execution per client instance. The gate could go, and with it the
      //   transport's knowledge of which request kind is best-effort.
      try
      {
         await _state.UpdateWhenAsync(() => _executing < ExchangeFraming.Window && (!bestEffort || !_bestEffortExecuting), () =>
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
