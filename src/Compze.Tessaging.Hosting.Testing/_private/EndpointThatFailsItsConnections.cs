using Compze.Tessaging.Endpoints.Discovery;
using Compze.Tessaging._internal.Transport;
using Compze.Threading.ResourceAccess;
using Compze.Threading.Tasks;

namespace Compze.Tessaging.Hosting.Testing._private;

///<summary>The <see cref="IEndpointThatFailsItsConnections"/>: listens through a <see cref="ConnectionListenerOutsideAnyEndpoint"/>,<br/>
/// and fails each connection it accepts on a task of its own, so that the listener goes on accepting meanwhile.</summary>
sealed class EndpointThatFailsItsConnections : IEndpointThatFailsItsConnections
{
   readonly ConnectionListenerOutsideAnyEndpoint _listener;
   readonly ConnectionFailure _failure;
   readonly Action? _asEachClientConnects;
   readonly CancellationTokenSource _stopping = new();
   readonly IThreadShared<List<Task>> _connectionsBeingFailed = IThreadShared.New(new List<Task>());
   bool _disposed;

   internal EndpointThatFailsItsConnections(ConnectionListenerOutsideAnyEndpoint listener, ConnectionFailure failure, Action? asEachClientConnects)
   {
      _listener = listener;
      _failure = failure;
      _asEachClientConnects = asEachClientConnects;
      _listener.StartListening(FailOnATaskOfItsOwn);
   }

   public EndpointAddress Address => _listener.Address;

   void FailOnATaskOfItsOwn(Stream connection) => _connectionsBeingFailed.Locked(it => it.Add(Task.Run(() => FailAsync(connection))));

   async Task FailAsync(Stream connection)
   {
      try
      {
         _asEachClientConnects?.Invoke();
         await _failure.FailAsync(connection, _stopping.Token).caf();
      }
      finally { await connection.DisposeAsync().caf(); }
   }

   ///<summary>Throws what failed while it listened, the first time. A later disposal does nothing.</summary>
   public async ValueTask DisposeAsync()
   {
      if(_disposed) return;
      _disposed = true;
      await _listener.DisposeAsync().caf();
      await _stopping.CancelAsync().caf();
      var connectionsBeingFailed = _connectionsBeingFailed.Locked(it => it.ToArray());
      await Task.WhenAll(connectionsBeingFailed).caf(ConfigureAwaitOptions.SuppressThrowing);
      _stopping.Dispose();

      List<Exception> failures = [.._listener.FailuresThatEndedItsAccepting, ..connectionsBeingFailed.SelectMany(it => it.Exception?.InnerExceptions ?? [])];
      if(failures.Count != 0) throw new AggregateException($"The endpoint that fails its connections at {Address.Uri} failed itself.", failures);
   }
}
